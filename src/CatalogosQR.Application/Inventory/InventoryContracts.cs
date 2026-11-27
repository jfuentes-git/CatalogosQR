using System.ComponentModel.DataAnnotations;
using CatalogosQR.Domain.Commerce;

namespace CatalogosQR.Application.Inventory;

public sealed record InventorySettingsSummary(bool ControlStockEnabled);
public sealed record InventoryItemSummary(Guid Id, Guid ProductId, string ProductName, string? Sku, decimal QuantityOnHand, string UnitCode, decimal? ReorderLevel, bool IsLowStock, Guid? CategoryId = null, string? CategoryName = null, string ProductStatus = "Active");
public sealed record InventoryMovementSummary(Guid Id, Guid InventoryItemId, string MovementType, decimal QuantityChange, decimal BalanceAfter, DateTime OccurredAtUtc, Guid? ActorUserId, Guid? OrderId, string? Note);

public sealed class UpdateStockControlRequest { public bool Enabled { get; init; } }
public sealed class ConfigureInventoryItemRequest
{
    [Required, MaxLength(20), RegularExpression("^[a-zA-Z0-9_-]+$")] public string UnitCode { get; init; } = "pza";
    [Range(typeof(decimal), "0", "999999999999999")] public decimal InitialQuantity { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? ReorderLevel { get; init; }
}
public sealed class CreateInventoryMovementRequest
{
    public InventoryMovementType MovementType { get; init; }
    [Range(typeof(decimal), "-999999999999999", "999999999999999")] public decimal Quantity { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
    [MaxLength(100)] public string? IdempotencyKey { get; init; }
}

public interface IInventoryService
{
    Task<InventorySettingsSummary> GetSettingsAsync(CancellationToken ct);
    Task<InventorySettingsSummary> SetControlStockAsync(bool enabled, CancellationToken ct);
    Task<IReadOnlyList<InventoryItemSummary>> GetItemsAsync(CancellationToken ct);
    Task<InventoryItemSummary> ConfigureProductAsync(Guid productId, ConfigureInventoryItemRequest request, CancellationToken ct);
    Task<IReadOnlyList<InventoryMovementSummary>> GetMovementsAsync(Guid productId, CancellationToken ct);
    Task<InventoryMovementSummary> CreateMovementAsync(Guid productId, CreateInventoryMovementRequest request, CancellationToken ct);
}
