using CatalogosQR.Application.Common;
using CatalogosQR.Application.Customers;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Customers;

public sealed class CustomerService(
    CatalogosQrDbContext db,
    ITenantContext tenant,
    IEntitlementService entitlements) : ICustomerService
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<CustomersOverviewResponse> GetOverviewAsync(string? search, string? status, CancellationToken ct)
    {
        await EnsureCustomersModuleAsync(ct);
        var tenantId = TenantId;
        var business = await db.Businesses.AsNoTracking().SingleAsync(x => x.TenantId == tenantId, ct);
        await EnsureGeneralPublicCustomerAsync(tenantId, business.Id, ct);

        var limit = await entitlements.GetLimitAsync("customers.max", ct);
        var isUnlimited = limit < 0;

        var customers = await db.Customers.AsNoTracking()
            .OrderByDescending(c => c.IsGeneralPublic)
            .ThenByDescending(c => c.LastOrderAtUtc ?? c.CreatedAtUtc)
            .ToListAsync(ct);

        var activeNonGeneralCount = customers.Count(c => c.IsActive && !c.IsGeneralPublic);
        var remaining = isUnlimited ? -1 : Math.Max(0, limit - activeNonGeneralCount);

        var paidOrdersByCustomer = await db.Orders.AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.CustomerId != null && o.Status != OrderStatus.Rejected && o.Status != OrderStatus.Canceled)
            .GroupBy(o => o.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Count = g.Count(), Total = g.Sum(x => x.Subtotal) })
            .ToDictionaryAsync(x => x.CustomerId, x => (x.Count, x.Total), ct);

        var now = DateTime.UtcNow;
        var q = (search ?? string.Empty).Trim().ToLowerInvariant();
        var st = (status ?? "all").Trim().ToLowerInvariant();

        var items = customers
            .Where(c =>
            {
                if (st == "active" && !c.IsActive) return false;
                if (st == "inactive" && c.IsActive) return false;
                if (string.IsNullOrEmpty(q)) return true;
                return $"{c.Name} {c.Phone} {c.Email} {c.DeliveryAddress}".ToLowerInvariant().Contains(q);
            })
            .Select(c =>
            {
                paidOrdersByCustomer.TryGetValue(c.Id, out var stats);
                var tenureDays = Math.Max(0, (int)(now - c.CreatedAtUtc).TotalDays);
                return new CustomerSummary(
                    c.Id, c.Name, c.Phone, c.Email, c.DeliveryAddress,
                    c.IsActive, c.IsGeneralPublic, c.CreatedAtUtc, c.LastOrderAtUtc,
                    stats.Count, stats.Total, tenureDays);
            })
            .ToList();

        return new CustomersOverviewResponse(limit, activeNonGeneralCount, remaining, isUnlimited, items);
    }

    public async Task<CustomerSummary> CreateAsync(SaveCustomerRequest request, CancellationToken ct)
    {
        await EnsureCustomersModuleAsync(ct);
        var tenantId = TenantId;
        var business = await db.Businesses.AsNoTracking().SingleAsync(x => x.TenantId == tenantId, ct);

        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("El nombre del cliente es obligatorio.");

        var normalizedPhone = NormalizePhone(request.Phone);
        if (normalizedPhone is null)
            throw new BusinessRuleException("El teléfono del cliente es obligatorio y debe contener al menos 7 dígitos.");

        var duplicate = await db.Customers.AnyAsync(c => c.NormalizedPhone == normalizedPhone, ct);
        if (duplicate)
            throw new BusinessRuleException("Ya existe un cliente registrado con ese número de teléfono.");

        var limit = await entitlements.GetLimitAsync("customers.max", ct);
        if (limit >= 0)
        {
            var activeCount = await db.Customers.CountAsync(c => c.IsActive && !c.IsGeneralPublic, ct);
            if (activeCount >= limit)
                throw new BusinessRuleException($"Alcanzaste el límite de {limit} clientes activos de tu plan actual. Puedes inactivar clientes antiguos, usar «Público en General» o mejorar tu plan.");
        }

        var entity = new Customer
        {
            TenantId = tenantId,
            BusinessId = business.Id,
            Name = name,
            Phone = Clean(request.Phone),
            NormalizedPhone = normalizedPhone,
            Email = Clean(request.Email),
            DeliveryAddress = Clean(request.DeliveryAddress),
            IsActive = true,
            IsGeneralPublic = false
        };

        db.Customers.Add(entity);
        await db.SaveChangesAsync(ct);

        return new CustomerSummary(entity.Id, entity.Name, entity.Phone, entity.Email, entity.DeliveryAddress,
            entity.IsActive, entity.IsGeneralPublic, entity.CreatedAtUtc, entity.LastOrderAtUtc, 0, 0m, 0);
    }

    public async Task<CustomerSummary> UpdateAsync(Guid customerId, SaveCustomerRequest request, CancellationToken ct)
    {
        await EnsureCustomersModuleAsync(ct);
        var entity = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId, ct)
            ?? throw new KeyNotFoundException("Cliente no encontrado.");

        if (entity.IsGeneralPublic)
            throw new BusinessRuleException("El cliente «Público en General» es del sistema y no se puede editar.");

        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("El nombre del cliente es obligatorio.");

        var normalizedPhone = NormalizePhone(request.Phone);
        if (normalizedPhone is null)
            throw new BusinessRuleException("El teléfono del cliente es obligatorio y debe contener al menos 7 dígitos.");

        var duplicate = await db.Customers.AnyAsync(c => c.Id != customerId && c.NormalizedPhone == normalizedPhone, ct);
        if (duplicate)
            throw new BusinessRuleException("Otro cliente ya tiene registrado ese número de teléfono.");

        entity.Name = name;
        entity.Phone = Clean(request.Phone);
        entity.NormalizedPhone = normalizedPhone;
        entity.Email = Clean(request.Email);
        entity.DeliveryAddress = Clean(request.DeliveryAddress);
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        var stats = await db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == entity.Id && o.Status != OrderStatus.Rejected && o.Status != OrderStatus.Canceled)
            .GroupBy(o => o.CustomerId)
            .Select(g => new { Count = g.Count(), Total = g.Sum(x => x.Subtotal) })
            .FirstOrDefaultAsync(ct);

        var tenureDays = Math.Max(0, (int)(DateTime.UtcNow - entity.CreatedAtUtc).TotalDays);
        return new CustomerSummary(entity.Id, entity.Name, entity.Phone, entity.Email, entity.DeliveryAddress,
            entity.IsActive, entity.IsGeneralPublic, entity.CreatedAtUtc, entity.LastOrderAtUtc,
            stats?.Count ?? 0, stats?.Total ?? 0m, tenureDays);
    }

    public async Task<CustomerSummary> SetStatusAsync(Guid customerId, bool isActive, CancellationToken ct)
    {
        await EnsureCustomersModuleAsync(ct);
        var entity = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId, ct)
            ?? throw new KeyNotFoundException("Cliente no encontrado.");

        if (entity.IsGeneralPublic)
            throw new BusinessRuleException("El cliente «Público en General» no puede inactivarse.");

        if (isActive && !entity.IsActive)
        {
            var limit = await entitlements.GetLimitAsync("customers.max", ct);
            if (limit >= 0)
            {
                var activeCount = await db.Customers.CountAsync(c => c.IsActive && !c.IsGeneralPublic, ct);
                if (activeCount >= limit)
                    throw new BusinessRuleException($"No se puede reactivar: tu plan permite máximo {limit} clientes activos.");
            }
        }

        entity.IsActive = isActive;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var stats = await db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == entity.Id && o.Status != OrderStatus.Rejected && o.Status != OrderStatus.Canceled)
            .GroupBy(o => o.CustomerId)
            .Select(g => new { Count = g.Count(), Total = g.Sum(x => x.Subtotal) })
            .FirstOrDefaultAsync(ct);

        var tenureDays = Math.Max(0, (int)(DateTime.UtcNow - entity.CreatedAtUtc).TotalDays);
        return new CustomerSummary(entity.Id, entity.Name, entity.Phone, entity.Email, entity.DeliveryAddress,
            entity.IsActive, entity.IsGeneralPublic, entity.CreatedAtUtc, entity.LastOrderAtUtc,
            stats?.Count ?? 0, stats?.Total ?? 0m, tenureDays);
    }

    public async Task<Guid?> EnsureCustomerForPaidOrderAsync(
        Guid tenantId,
        string customerName,
        string customerPhone,
        string? deliveryAddress,
        DateTime paidAtUtc,
        CancellationToken ct)
    {
        if (!await entitlements.HasActiveModuleAsync(tenantId, "CUSTOMERS", ct))
            return null;

        var business = await db.Businesses.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (business is null) return null;

        var generalPublic = await EnsureGeneralPublicCustomerAsync(tenantId, business.Id, ct);
        var normalizedPhone = NormalizePhone(customerPhone);
        var cleanName = string.IsNullOrWhiteSpace(customerName) ? "Cliente" : customerName.Trim();
        var cleanAddress = Clean(deliveryAddress);

        Customer? existing = null;
        if (normalizedPhone is not null)
        {
            existing = await db.Customers.IgnoreQueryFilters()
                .SingleOrDefaultAsync(c => c.TenantId == tenantId && c.NormalizedPhone == normalizedPhone, ct);
        }

        if (existing is not null)
        {
            if (!string.IsNullOrWhiteSpace(cleanName) && !existing.IsGeneralPublic)
                existing.Name = cleanName;
            if (!string.IsNullOrWhiteSpace(cleanAddress))
                existing.DeliveryAddress = cleanAddress;
            existing.LastOrderAtUtc = paidAtUtc;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            return existing.Id;
        }

        // Verificar límite de clientes del plan; si se alcanzó, asignar a Público en General sin bloquear la venta.
        var limit = await entitlements.GetLimitAsync("customers.max", ct);
        if (limit >= 0)
        {
            var activeCount = await db.Customers.IgnoreQueryFilters()
                .CountAsync(c => c.TenantId == tenantId && c.IsActive && !c.IsGeneralPublic, ct);
            if (activeCount >= limit)
            {
                generalPublic.LastOrderAtUtc = paidAtUtc;
                generalPublic.UpdatedAtUtc = DateTime.UtcNow;
                return generalPublic.Id;
            }
        }

        var created = new Customer
        {
            TenantId = tenantId,
            BusinessId = business.Id,
            Name = cleanName,
            Phone = Clean(customerPhone),
            NormalizedPhone = normalizedPhone,
            DeliveryAddress = cleanAddress,
            IsActive = true,
            IsGeneralPublic = false,
            LastOrderAtUtc = paidAtUtc
        };
        db.Customers.Add(created);
        return created.Id;
    }

    private async Task<Customer> EnsureGeneralPublicCustomerAsync(Guid tenantId, Guid businessId, CancellationToken ct)
    {
        var existing = await db.Customers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(c => c.TenantId == tenantId && c.IsGeneralPublic, ct);
        if (existing is not null) return existing;

        var general = new Customer
        {
            TenantId = tenantId,
            BusinessId = businessId,
            Name = "Público en General",
            IsActive = true,
            IsGeneralPublic = true
        };
        db.Customers.Add(general);
        await db.SaveChangesAsync(ct);
        return general;
    }

    private async Task EnsureCustomersModuleAsync(CancellationToken ct)
    {
        if (!await entitlements.HasActiveModuleAsync(TenantId, "CUSTOMERS", ct))
            throw new UnauthorizedAccessException("El módulo de Clientes no está activo para este negocio.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length >= 7 ? digits : null;
    }
}
