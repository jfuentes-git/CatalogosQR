using System.Data;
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
        var rows = await (from item in db.InventoryItems.AsNoTracking()
                          join product in db.Products.AsNoTracking() on new { item.TenantId, Id = item.ProductId } equals new { product.TenantId, product.Id }
                          join cat in db.Categories.AsNoTracking() on new { product.TenantId, Id = product.CategoryId } equals new { cat.TenantId, Id = (Guid?)cat.Id } into cats
                          from category in cats.DefaultIfEmpty()
                          where item.IsActive
                          orderby product.Name
                          select new InventoryItemSummary(
                              item.Id,
                              item.ProductId,
                              product.Name,
                              product.Sku,
                              item.QuantityOnHand,
                              item.UnitCode,
                              item.ReorderLevel,
                              item.ReorderLevel.HasValue && item.QuantityOnHand <= item.ReorderLevel.Value,
                              product.CategoryId,
                              category != null ? category.Name : null,
                              product.Status.ToString()))
            .ToListAsync(ct);
        return rows;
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
        return new InventoryItemSummary(item.Id, product.Id, product.Name, product.Sku, item.QuantityOnHand, item.UnitCode,
            item.ReorderLevel, item.ReorderLevel.HasValue && item.QuantityOnHand <= item.ReorderLevel.Value,
            product.CategoryId, categoryName, product.Status.ToString());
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
            balance -= movement.QuantityChange;
        }
        return output;
    }

    public async Task<InventoryMovementSummary> CreateMovementAsync(Guid productId, CreateInventoryMovementRequest request, CancellationToken ct)
    {
        await EnsureModuleAsync(ct);
        if (request.MovementType is InventoryMovementType.OrderDeduction or InventoryMovementType.OrderReturn)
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

    private async Task EnsureModuleAsync(CancellationToken ct)
    {
        if (!await entitlements.HasActiveModuleAsync(TenantId, "INVENTORY", ct))
            throw new UnauthorizedAccessException("El módulo Premium de Inventario no está activo.");
    }
}
