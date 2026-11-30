using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "PlatformAdmin")]
[Route("api/admin/platform")]
public sealed class AdminPlatformController(CatalogosQrDbContext db) : ControllerBase
{
    [HttpGet("customers")]
    public async Task<ActionResult<IReadOnlyList<AdminPlatformCustomerItem>>> GetPlatformUsers(CancellationToken ct)
    {
        var allMemberships = await (from tu in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                                    join u in db.Users.AsNoTracking() on tu.UserId equals u.Id
                                    join b in db.Businesses.IgnoreQueryFilters().AsNoTracking() on tu.TenantId equals b.TenantId
                                    join r in db.DomainRoles.IgnoreQueryFilters().AsNoTracking() on tu.RoleId equals r.Id
                                    select new
                                    {
                                        u.Id,
                                        u.DisplayName,
                                        Email = u.Email ?? string.Empty,
                                        u.PhoneNumber,
                                        u.JobTitle,
                                        u.IsPlatformAdmin,
                                        tu.TenantId,
                                        BusinessName = b.Name,
                                        RoleCode = r.Code,
                                        RoleName = r.Name,
                                        IsActive = tu.Status == 1,
                                        tu.JoinedAtUtc
                                    }).ToListAsync(ct);

        var byTenant = allMemberships.GroupBy(x => x.TenantId).ToList();
        var output = new List<AdminPlatformCustomerItem>(byTenant.Count);

        foreach (var group in byTenant)
        {
            var owner = group
                .Where(x => x.RoleCode == "OWNER")
                .OrderByDescending(x => x.IsActive)
                .ThenBy(x => x.JoinedAtUtc)
                .FirstOrDefault()
                ?? group.OrderByDescending(x => x.IsActive).ThenBy(x => x.JoinedAtUtc).First();

            var attached = group
                .Where(x => x.Id != owner.Id)
                .OrderByDescending(x => x.IsActive)
                .ThenBy(x => x.DisplayName)
                .Select(x => new AdminPlatformAttachedUserItem(
                    x.Id,
                    x.DisplayName,
                    x.Email,
                    x.PhoneNumber,
                    x.JobTitle,
                    x.RoleCode,
                    x.RoleName,
                    x.IsActive,
                    x.JoinedAtUtc))
                .ToArray();

            output.Add(new AdminPlatformCustomerItem(
                owner.Id,
                owner.DisplayName,
                owner.Email,
                owner.PhoneNumber,
                owner.JobTitle,
                owner.IsPlatformAdmin,
                owner.TenantId,
                owner.BusinessName,
                owner.RoleCode,
                owner.RoleName,
                owner.IsActive,
                owner.JoinedAtUtc,
                attached.Length,
                attached));
        }

        return Ok(output
            .OrderByDescending(x => x.JoinedAtUtc ?? DateTime.MinValue)
            .ThenBy(x => x.BusinessName)
            .ToList());
    }

    [HttpGet("businesses")]
    public async Task<ActionResult<IReadOnlyList<AdminPlatformBusinessItem>>> GetBusinesses(CancellationToken ct)
    {
        var businesses = await (from b in db.Businesses.IgnoreQueryFilters().AsNoTracking()
                                join t in db.Tenants.AsNoTracking() on b.TenantId equals t.Id
                                orderby t.CreatedAtUtc descending
                                select new
                                {
                                    b.TenantId,
                                    b.Name,
                                    b.Slug,
                                    b.WhatsAppNumber,
                                    b.City,
                                    b.State,
                                    TenantStatus = t.Status.ToString(),
                                    t.CreatedAtUtc
                                }).ToListAsync(ct);

        var tenantIds = businesses.Select(x => x.TenantId).ToArray();

        var subscriptions = await db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => tenantIds.Contains(s.TenantId))
            .OrderByDescending(s => s.StartedAtUtc)
            .ThenByDescending(s => s.CreatedAtUtc)
            .Select(s => new { s.TenantId, s.PlanCode, Status = s.Status.ToString(), s.CurrentPeriodEndUtc })
            .ToListAsync(ct);
        var subByTenant = subscriptions.GroupBy(s => s.TenantId).ToDictionary(g => g.Key, g => g.First());

        var catalogCounts = await db.Catalogs.IgnoreQueryFilters().AsNoTracking()
            .Where(c => tenantIds.Contains(c.TenantId) && c.Status != CatalogStatus.Archived)
            .GroupBy(c => c.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, ct);

        var productCounts = await db.Products.IgnoreQueryFilters().AsNoTracking()
            .Where(p => tenantIds.Contains(p.TenantId) && p.Status != ProductStatus.Archived)
            .GroupBy(p => p.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, ct);

        var activeUsers = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(tu => tenantIds.Contains(tu.TenantId) && tu.Status == 1)
            .GroupBy(tu => tu.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, ct);

        var owners = await (from tu in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                            join r in db.DomainRoles.IgnoreQueryFilters().AsNoTracking() on tu.RoleId equals r.Id
                            join u in db.Users.AsNoTracking() on tu.UserId equals u.Id
                            where tenantIds.Contains(tu.TenantId) && tu.Status == 1 && r.Code == "OWNER"
                            select new { tu.TenantId, u.DisplayName, Email = u.Email ?? string.Empty, u.IsPlatformAdmin })
            .ToListAsync(ct);
        var ownerByTenant = owners.GroupBy(x => x.TenantId).ToDictionary(g => g.Key, g => g.First());

        var output = businesses.Select(b =>
        {
            subByTenant.TryGetValue(b.TenantId, out var sub);
            ownerByTenant.TryGetValue(b.TenantId, out var owner);
            var isSuperAdminTenant = owner?.IsPlatformAdmin == true;

            return new AdminPlatformBusinessItem(
                b.TenantId,
                b.Name,
                b.Slug,
                b.TenantStatus,
                owner?.DisplayName,
                owner?.Email,
                isSuperAdminTenant ? "PREMIUM" : (sub?.PlanCode ?? "FREE"),
                isSuperAdminTenant ? "Active" : (sub?.Status ?? "Active"),
                isSuperAdminTenant ? null : sub?.CurrentPeriodEndUtc,
                catalogCounts.GetValueOrDefault(b.TenantId),
                productCounts.GetValueOrDefault(b.TenantId),
                activeUsers.GetValueOrDefault(b.TenantId),
                b.WhatsAppNumber,
                string.Join(", ", new[] { b.City, b.State }.Where(v => !string.IsNullOrWhiteSpace(v))),
                b.CreatedAtUtc);
        }).ToList();

        return Ok(output);
    }

    [HttpGet("payments")]
    public async Task<ActionResult<IReadOnlyList<AdminPlatformPaymentItem>>> GetAllPayments(CancellationToken ct)
    {
        var items = await (from p in db.Payments.IgnoreQueryFilters().AsNoTracking()
                           join b in db.Businesses.IgnoreQueryFilters().AsNoTracking() on p.TenantId equals b.TenantId
                           orderby p.CreatedAtUtc descending
                           select new AdminPlatformPaymentItem(
                               p.Id,
                               p.TenantId,
                               b.Name,
                               p.TargetPlanCode ?? "N/A",
                               p.TargetPlanCode ?? "Plan",
                               p.Method.ToString(),
                               p.Status.ToString(),
                               p.Amount,
                               p.Currency,
                               p.AmountUsdSnapshot,
                               p.AmountUsdSnapshot.HasValue ? "USD" : null,
                               p.ExchangeRateSnapshot,
                               p.ExternalReference,
                               p.SelectedModules,
                               p.ValidationNote,
                               p.CreatedAtUtc,
                               p.ValidatedAtUtc))
            .ToListAsync(ct);

        return Ok(items);
    }
}

public sealed record AdminPlatformAttachedUserItem(
    Guid UserId,
    string DisplayName,
    string Email,
    string? PhoneNumber,
    string? JobTitle,
    string? RoleCode,
    string? RoleName,
    bool IsActive,
    DateTime? JoinedAtUtc);

public sealed record AdminPlatformCustomerItem(
    Guid UserId,
    string DisplayName,
    string Email,
    string? PhoneNumber,
    string? JobTitle,
    bool IsPlatformAdmin,
    Guid? TenantId,
    string? BusinessName,
    string? RoleCode,
    string? RoleName,
    bool IsActive,
    DateTime? JoinedAtUtc,
    int AttachedUsersCount,
    IReadOnlyList<AdminPlatformAttachedUserItem> AttachedUsers);

public sealed record AdminPlatformBusinessItem(
    Guid TenantId,
    string Name,
    string Slug,
    string TenantStatus,
    string? OwnerName,
    string? OwnerEmail,
    string PlanCode,
    string SubscriptionStatus,
    DateTime? CurrentPeriodEndUtc,
    int ActiveCatalogs,
    int ActiveProducts,
    int ActiveUsers,
    string? WhatsAppNumber,
    string? Location,
    DateTime CreatedAtUtc);

public sealed record AdminPlatformPaymentItem(
    Guid Id,
    Guid TenantId,
    string BusinessName,
    string PlanCode,
    string PlanName,
    string Method,
    string Status,
    decimal Amount,
    string Currency,
    decimal? OriginalAmount,
    string? OriginalCurrency,
    decimal? ExchangeRate,
    string? Reference,
    string? RequestedModules,
    string? ReviewNotes,
    DateTime CreatedAtUtc,
    DateTime? ReviewedAtUtc);
