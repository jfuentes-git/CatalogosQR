using System.Data;
using System.Globalization;
using System.Text;
using CatalogosQR.Domain.Catalog;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Inventory;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Inventory;

public sealed class InventoryService(CatalogosQrDbContext db, ITenantContext tenant, IEntitlementService entitlements) : IInventoryService
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<InventorySettingsSummary> GetSettingsAsync(CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        var settings = await db.InventorySettings.AsNoTracking().SingleOrDefaultAsync(ct);
        return new InventorySettingsSummary(settings?.ControlStockEnabled ?? false);
    }

    public async Task<InventorySettingsSummary> SetControlStockAsync(bool enabled, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        var settings = await db.InventorySettings.SingleOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new InventorySettings { TenantId = TenantId };
            db.InventorySettings.Add(settings);
        }
        settings.ControlStockEnabled = enabled;
        settings.UpdatedByUserId = tenant.UserId;
        settings.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return new InventorySettingsSummary(settings.ControlStockEnabled);
    }

    public async Task<IReadOnlyList<InventoryItemSummary>> GetItemsAsync(CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        var catalogLinks = await (from cp in db.CatalogProducts.AsNoTracking()
                                  join c in db.Catalogs.AsNoTracking() on new { cp.TenantId, Id = cp.CatalogId } equals new { c.TenantId, c.Id }
                                  where c.Status != CatalogStatus.Archived
                                  select new { cp.ProductId, c.Name })
            .ToListAsync(ct);
        var catalogNamesByProduct = catalogLinks
            .GroupBy(x => x.ProductId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Name).Distinct().OrderBy(n => n).ToArray());

        var rows = await (from item in db.InventoryItems.AsNoTracking()
                          join product in db.Products.AsNoTracking() on new { item.TenantId, Id = item.ProductId } equals new { product.TenantId, product.Id }
                          join cat in db.Categories.AsNoTracking() on new { product.TenantId, Id = product.CategoryId } equals new { cat.TenantId, Id = (Guid?)cat.Id } into cats
                          from category in cats.DefaultIfEmpty()
                          where item.IsActive
                          orderby product.Name
                          select new
                          {
                              item.Id,
                              item.ProductId,
                              ProductName = product.Name,
                              product.Sku,
                              item.QuantityOnHand,
                              item.QuantityReserved,
                              item.UnitCode,
                              item.ReorderLevel,
                              product.CategoryId,
                              CategoryName = category != null ? category.Name : null,
                              ProductStatus = product.Status.ToString()
                          })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var available = Math.Max(0m, r.QuantityOnHand - r.QuantityReserved);
            return new InventoryItemSummary(
                r.Id,
                r.ProductId,
                r.ProductName,
                r.Sku,
                r.QuantityOnHand,
                r.UnitCode,
                r.ReorderLevel,
                r.ReorderLevel.HasValue && available <= r.ReorderLevel.Value,
                r.CategoryId,
                r.CategoryName,
                r.ProductStatus,
                r.QuantityReserved,
                available,
                catalogNamesByProduct.GetValueOrDefault(r.ProductId, Array.Empty<string>()));
        }).ToArray();
    }

    public async Task<InventoryItemSummary> ConfigureProductAsync(Guid productId, ConfigureInventoryItemRequest request, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId && x.Status != ProductStatus.Archived, ct)
            ?? throw new KeyNotFoundException("Producto no encontrado.");
        var item = await db.InventoryItems.SingleOrDefaultAsync(x => x.ProductId == productId, ct);
        if (item is null)
        {
            item = new InventoryItem { TenantId = TenantId, ProductId = productId, UnitCode = request.UnitCode.Trim().ToLowerInvariant(), ReorderLevel = request.ReorderLevel };
            db.InventoryItems.Add(item);
            if (request.InitialQuantity > 0)
            {
                item.QuantityOnHand = request.InitialQuantity;
                db.InventoryMovements.Add(new InventoryMovement
                {
                    TenantId = TenantId, InventoryItemId = item.Id, MovementType = InventoryMovementType.Entry,
                    QuantityChange = request.InitialQuantity, OccurredAtUtc = DateTime.UtcNow, ActorUserId = tenant.UserId,
                    IdempotencyKey = $"initial:{item.Id:N}", Note = "Existencia inicial"
                });
            }
        }
        else
        {
            item.UnitCode = request.UnitCode.Trim().ToLowerInvariant();
            item.ReorderLevel = request.ReorderLevel;
            item.UpdatedAtUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var categoryName = product.CategoryId.HasValue
            ? await db.Categories.AsNoTracking().Where(x => x.Id == product.CategoryId.Value).Select(x => x.Name).FirstOrDefaultAsync(ct)
            : null;
        var catalogNames = await (from cp in db.CatalogProducts.AsNoTracking()
                                  join c in db.Catalogs.AsNoTracking() on new { cp.TenantId, Id = cp.CatalogId } equals new { c.TenantId, c.Id }
                                  where cp.ProductId == productId && c.Status != CatalogStatus.Archived
                                  select c.Name).Distinct().OrderBy(n => n).ToListAsync(ct);
        var available = Math.Max(0m, item.QuantityOnHand - item.QuantityReserved);
        return new InventoryItemSummary(item.Id, product.Id, product.Name, product.Sku, item.QuantityOnHand, item.UnitCode,
            item.ReorderLevel, item.ReorderLevel.HasValue && available <= item.ReorderLevel.Value,
            product.CategoryId, categoryName, product.Status.ToString(), item.QuantityReserved, available, catalogNames);
    }

    public async Task<IReadOnlyList<InventoryMovementSummary>> GetMovementsAsync(Guid productId, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        var item = await db.InventoryItems.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("El producto no tiene control de inventario configurado.");
        var movements = await db.InventoryMovements.AsNoTracking().Where(x => x.InventoryItemId == item.Id)
            .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
        var balance = item.QuantityOnHand;
        var output = new List<InventoryMovementSummary>(movements.Count);
        foreach (var movement in movements)
        {
            output.Add(new InventoryMovementSummary(movement.Id, item.Id, movement.MovementType.ToString(), movement.QuantityChange,
                balance, movement.OccurredAtUtc, movement.ActorUserId, movement.OrderId, movement.Note));
            if (movement.MovementType is not (InventoryMovementType.OrderReserve or InventoryMovementType.OrderRelease))
                balance -= movement.QuantityChange;
        }
        return output;
    }

    public async Task<InventoryMovementSummary> CreateMovementAsync(Guid productId, CreateInventoryMovementRequest request, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        if (request.MovementType is InventoryMovementType.OrderDeduction or InventoryMovementType.OrderReturn or InventoryMovementType.OrderReserve or InventoryMovementType.OrderRelease)
            throw new BusinessRuleException("Los movimientos de pedido solo los genera el flujo de pedidos.");
        var delta = request.MovementType switch
        {
            InventoryMovementType.Entry when request.Quantity > 0 => request.Quantity,
            InventoryMovementType.Exit when request.Quantity > 0 => -request.Quantity,
            InventoryMovementType.Adjustment when request.Quantity != 0 => request.Quantity,
            _ => throw new BusinessRuleException("La cantidad debe ser positiva para entradas y salidas, y distinta de cero para ajustes.")
        };
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await db.InventoryItems.SingleOrDefaultAsync(x => x.ProductId == productId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("El producto no tiene control de inventario configurado.");
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var previous = await db.InventoryMovements.AsNoTracking().FirstOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
            if (previous is not null)
            {
                if (previous.InventoryItemId != item.Id)
                    throw new BusinessRuleException("La clave de idempotencia ya se utilizó para otro producto.");
                return new InventoryMovementSummary(previous.Id, item.Id, previous.MovementType.ToString(), previous.QuantityChange,
                    item.QuantityOnHand, previous.OccurredAtUtc, previous.ActorUserId, previous.OrderId, previous.Note);
            }
        }
        if (item.QuantityOnHand + delta < 0) throw new BusinessRuleException("La salida dejaría existencias negativas.");
        if (delta < 0 && item.QuantityOnHand + delta < item.QuantityReserved)
            throw new BusinessRuleException($"No puedes descontar por debajo del stock reservado en pedidos activos ({item.QuantityReserved} {item.UnitCode}).");
        item.QuantityOnHand += delta;
        item.UpdatedAtUtc = DateTime.UtcNow;
        var movement = new InventoryMovement
        {
            TenantId = TenantId, InventoryItemId = item.Id, MovementType = request.MovementType, QuantityChange = delta,
            OccurredAtUtc = DateTime.UtcNow, ActorUserId = tenant.UserId, IdempotencyKey = request.IdempotencyKey?.Trim(), Note = request.Note?.Trim()
        };
        db.InventoryMovements.Add(movement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new InventoryMovementSummary(movement.Id, item.Id, movement.MovementType.ToString(), delta,
            item.QuantityOnHand, movement.OccurredAtUtc, movement.ActorUserId, movement.OrderId, movement.Note);
    }

    public async Task<RawMaterialListResponse> GetRawMaterialsAsync(CancellationToken ct)
    {
        EnsureCatalogOrInventoryAccess();
        var limit = await entitlements.GetLimitAsync("raw_materials.max", ct);
        var items = await db.RawMaterials.AsNoTracking()
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);
        var activeCount = items.Count(x => x.IsActive);
        int? remaining = limit < 0 ? null : Math.Max(0, limit - activeCount);
        var mapped = items.Select(ToRawMaterialSummary).ToArray();
        return new RawMaterialListResponse(activeCount, limit, remaining, mapped);
    }

    public async Task<RawMaterialSummary> CreateRawMaterialAsync(CreateRawMaterialRequest request, CancellationToken ct)
    {
        EnsureCatalogOrInventoryAccess();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var limit = await entitlements.GetLimitAsync("raw_materials.max", ct);
        var activeCount = await db.RawMaterials.CountAsync(x => x.IsActive, ct);
        if (limit >= 0 && activeCount >= limit)
            throw new BusinessRuleException($"Se alcanzó el límite de materias primas del plan ({limit}).");

        await EnsureUniqueRawMaterialNameAsync(request.Name, null, ct);

        var sku = string.IsNullOrWhiteSpace(request.Sku) ? await GenerateNextRawMaterialSkuAsync(ct) : request.Sku.Trim();
        if (await db.RawMaterials.AsNoTracking().AnyAsync(x => x.Sku == sku, ct))
            throw new BusinessRuleException($"Ya existe una materia prima con el SKU '{sku}'.");

        var now = DateTime.UtcNow;
        var entity = new RawMaterial
        {
            TenantId = TenantId,
            Name = request.Name.Trim(),
            Sku = sku,
            Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim(),
            UnitCode = request.UnitCode.Trim().ToLowerInvariant(),
            QuantityOnHand = request.InitialQuantity,
            ReorderLevel = request.ReorderLevel,
            UnitCost = request.UnitCost,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "MXN" : request.Currency.Trim().ToUpperInvariant(),
            SupplierName = string.IsNullOrWhiteSpace(request.SupplierName) ? null : request.SupplierName.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            IsActive = true
        };
        db.RawMaterials.Add(entity);
        if (request.InitialQuantity > 0)
        {
            db.RawMaterialMovements.Add(new RawMaterialMovement
            {
                TenantId = TenantId,
                RawMaterialId = entity.Id,
                MovementType = RawMaterialMovementType.Purchase,
                QuantityChange = request.InitialQuantity,
                UnitCostSnapshot = request.UnitCost,
                OccurredAtUtc = now,
                ActorUserId = tenant.UserId,
                Note = "Existencia inicial"
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToRawMaterialSummary(entity);
    }

    public async Task<RawMaterialSummary> UpdateRawMaterialAsync(Guid rawMaterialId, UpdateRawMaterialRequest request, CancellationToken ct)
    {
        EnsureCatalogOrInventoryAccess();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var entity = await db.RawMaterials.SingleOrDefaultAsync(x => x.Id == rawMaterialId, ct)
            ?? throw new KeyNotFoundException("Materia prima no encontrada.");

        if (!entity.IsActive && request.IsActive)
        {
            var limit = await entitlements.GetLimitAsync("raw_materials.max", ct);
            var activeCount = await db.RawMaterials.CountAsync(x => x.IsActive, ct);
            if (limit >= 0 && activeCount >= limit)
                throw new BusinessRuleException($"Se alcanzó el límite de materias primas del plan ({limit}).");
        }

        if (request.IsActive)
            await EnsureUniqueRawMaterialNameAsync(request.Name, rawMaterialId, ct);

        var sku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
        if (sku is not null && await db.RawMaterials.AsNoTracking().AnyAsync(x => x.Sku == sku && x.Id != rawMaterialId, ct))
            throw new BusinessRuleException($"Ya existe una materia prima con el SKU '{sku}'.");

        entity.Name = request.Name.Trim();
        entity.Sku = sku;
        entity.Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim();
        entity.UnitCode = request.UnitCode.Trim().ToLowerInvariant();
        entity.ReorderLevel = request.ReorderLevel;
        entity.UnitCost = request.UnitCost;
        entity.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "MXN" : request.Currency.Trim().ToUpperInvariant();
        entity.SupplierName = string.IsNullOrWhiteSpace(request.SupplierName) ? null : request.SupplierName.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        entity.IsActive = request.IsActive;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToRawMaterialSummary(entity);
    }

    public async Task<IReadOnlyList<RawMaterialMovementSummary>> GetRawMaterialMovementsAsync(Guid rawMaterialId, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        var material = await db.RawMaterials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == rawMaterialId, ct)
            ?? throw new KeyNotFoundException("Materia prima no encontrada.");
        var movements = await db.RawMaterialMovements.AsNoTracking()
            .Where(x => x.RawMaterialId == rawMaterialId)
            .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);
        var balance = material.QuantityOnHand;
        var output = new List<RawMaterialMovementSummary>(movements.Count);
        foreach (var movement in movements)
        {
            output.Add(new RawMaterialMovementSummary(
                movement.Id, rawMaterialId, movement.MovementType.ToString(), movement.QuantityChange,
                balance, movement.UnitCostSnapshot, movement.OccurredAtUtc, movement.ActorUserId, movement.Note));
            balance -= movement.QuantityChange;
        }
        return output;
    }

    public async Task<RawMaterialMovementSummary> CreateRawMaterialMovementAsync(Guid rawMaterialId, CreateRawMaterialMovementRequest request, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        var delta = request.MovementType switch
        {
            RawMaterialMovementType.Purchase when request.Quantity > 0 => request.Quantity,
            RawMaterialMovementType.ProductionOut when request.Quantity > 0 => -request.Quantity,
            RawMaterialMovementType.Waste when request.Quantity > 0 => -request.Quantity,
            RawMaterialMovementType.Adjustment when request.Quantity != 0 => request.Quantity,
            _ => throw new BusinessRuleException("La cantidad debe ser positiva para compras, salidas y mermas, y distinta de cero para ajustes.")
        };
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var material = await db.RawMaterials.SingleOrDefaultAsync(x => x.Id == rawMaterialId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Materia prima no encontrada o inactiva.");
        if (material.QuantityOnHand + delta < 0)
            throw new BusinessRuleException("El movimiento dejaría existencias negativas.");
        var now = DateTime.UtcNow;
        material.QuantityOnHand += delta;
        if (request.MovementType == RawMaterialMovementType.Purchase && request.UnitCost.HasValue)
            material.UnitCost = request.UnitCost.Value;
        material.UpdatedAtUtc = now;

        var movement = new RawMaterialMovement
        {
            TenantId = TenantId,
            RawMaterialId = material.Id,
            MovementType = request.MovementType,
            QuantityChange = delta,
            UnitCostSnapshot = request.UnitCost ?? material.UnitCost,
            OccurredAtUtc = now,
            ActorUserId = tenant.UserId,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        };
        db.RawMaterialMovements.Add(movement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new RawMaterialMovementSummary(
            movement.Id, material.Id, movement.MovementType.ToString(), delta,
            material.QuantityOnHand, movement.UnitCostSnapshot, movement.OccurredAtUtc, movement.ActorUserId, movement.Note);
    }

    private static RawMaterialSummary ToRawMaterialSummary(RawMaterial x) => new(
        x.Id, x.Name, x.Sku, x.Category, x.UnitCode, x.QuantityOnHand, x.ReorderLevel,
        x.ReorderLevel.HasValue && x.QuantityOnHand <= x.ReorderLevel.Value,
        x.UnitCost, x.Currency, x.SupplierName, x.Notes, x.IsActive, x.CreatedAtUtc);

    private async Task EnsureUniqueRawMaterialNameAsync(string rawName, Guid? excludeId, CancellationToken ct)
    {
        var target = NormalizeComparableName(rawName);
        if (string.IsNullOrEmpty(target)) return;
        var existing = await db.RawMaterials.AsNoTracking()
            .Where(x => x.IsActive && (!excludeId.HasValue || x.Id != excludeId.Value))
            .Select(x => new { x.Name, x.Sku })
            .ToListAsync(ct);
        var duplicate = existing.FirstOrDefault(x => NormalizeComparableName(x.Name) == target);
        if (duplicate is not null)
        {
            var skuText = string.IsNullOrWhiteSpace(duplicate.Sku) ? "sin SKU" : duplicate.Sku;
            throw new BusinessRuleException($"Ya existe una materia prima activa llamada '{duplicate.Name}' (SKU: {skuText}).");
        }
    }

    private static string NormalizeComparableName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace) { sb.Append(' '); lastWasSpace = true; }
            }
            else
            {
                sb.Append(char.ToLowerInvariant(ch));
                lastWasSpace = false;
            }
        }
        return sb.ToString().Trim();
    }

    private async Task<string> GenerateNextRawMaterialSkuAsync(CancellationToken ct)
    {
        var existing = await db.RawMaterials.AsNoTracking().Where(x => x.Sku != null).Select(x => x.Sku!).ToListAsync(ct);
        var max = 0;
        foreach (var s in existing)
        {
            if (s.StartsWith("MP-", StringComparison.OrdinalIgnoreCase) && int.TryParse(s[3..], out var n) && n > max)
                max = n;
        }
        return $"MP-{(max + 1):D6}";
    }

    private void EnsureCatalogOrInventoryAccess()
    {
        _ = TenantId;
        if (!tenant.IsTenantOwner && !tenant.IsPlatformAdmin && !tenant.HasModuleAccess("CATALOGS") && !tenant.HasModuleAccess("INVENTORY"))
            throw new UnauthorizedAccessException("No tienes permiso para acceder a Materias primas.");
    }

    private async Task EnsureModuleAsync(CancellationToken ct)
    {
        if (!await entitlements.HasActiveModuleAsync(TenantId, "INVENTORY", ct))
            throw new UnauthorizedAccessException("El módulo Premium de Inventario no está activo.");
    }
}
