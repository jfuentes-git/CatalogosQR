using System.ComponentModel.DataAnnotations;
using CatalogosQR.Domain.Commerce;

namespace CatalogosQR.Application.Inventory;

public sealed record InventorySettingsSummary(bool ControlStockEnabled);
public sealed record InventoryItemSummary(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string? Sku,
    decimal QuantityOnHand,
    string UnitCode,
    decimal? ReorderLevel,
    bool IsLowStock,
    Guid? CategoryId = null,
    string? CategoryName = null,
    string ProductStatus = "Active",
    decimal QuantityReserved = 0m,
    decimal QuantityAvailable = 0m,
    IReadOnlyList<string>? CatalogNames = null);
public sealed record InventoryMovementSummary(Guid Id, Guid InventoryItemId, string MovementType, decimal QuantityChange, decimal BalanceAfter, DateTime OccurredAtUtc, Guid? ActorUserId, Guid? OrderId, string? Note);

public sealed record RawMaterialSummary(
    Guid Id,
    string Name,
    string? Sku,
    string? Category,
    string UnitCode,
    decimal QuantityOnHand,
    decimal? ReorderLevel,
    bool IsLowStock,
    decimal? UnitCost,
    string Currency,
    string? SupplierName,
    string? Notes,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record RawMaterialListResponse(
    int ActiveCount,
    int Limit,
    int? Remaining,
    IReadOnlyList<RawMaterialSummary> Items);

public sealed record RawMaterialMovementSummary(
    Guid Id,
    Guid RawMaterialId,
    string MovementType,
    decimal QuantityChange,
    decimal BalanceAfter,
    decimal? UnitCostSnapshot,
    DateTime OccurredAtUtc,
    Guid? ActorUserId,
    string? Note);

public sealed class CreateRawMaterialRequest
{
    [Required, MaxLength(160)] public string Name { get; init; } = string.Empty;
    [MaxLength(80)] public string? Sku { get; init; }
    [MaxLength(100)] public string? Category { get; init; }
    [Required, MaxLength(20), RegularExpression("^[a-zA-Z0-9_-]+$")] public string UnitCode { get; init; } = "kg";
    [Range(typeof(decimal), "0", "999999999999999")] public decimal InitialQuantity { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? ReorderLevel { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? UnitCost { get; init; }
    [RegularExpression("^[A-Z]{3}$")] public string Currency { get; init; } = "MXN";
    [MaxLength(160)] public string? SupplierName { get; init; }
    [MaxLength(500)] public string? Notes { get; init; }
}

public sealed class UpdateRawMaterialRequest
{
    [Required, MaxLength(160)] public string Name { get; init; } = string.Empty;
    [MaxLength(80)] public string? Sku { get; init; }
    [MaxLength(100)] public string? Category { get; init; }
    [Required, MaxLength(20), RegularExpression("^[a-zA-Z0-9_-]+$")] public string UnitCode { get; init; } = "kg";
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? ReorderLevel { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? UnitCost { get; init; }
    [RegularExpression("^[A-Z]{3}$")] public string Currency { get; init; } = "MXN";
    [MaxLength(160)] public string? SupplierName { get; init; }
    [MaxLength(500)] public string? Notes { get; init; }
    public bool IsActive { get; init; } = true;
}

public sealed class CreateRawMaterialMovementRequest
{
    public RawMaterialMovementType MovementType { get; init; }
    [Range(typeof(decimal), "-999999999999999", "999999999999999")] public decimal Quantity { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? UnitCost { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
}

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
    Task<RawMaterialListResponse> GetRawMaterialsAsync(CancellationToken ct);
    Task<RawMaterialSummary> CreateRawMaterialAsync(CreateRawMaterialRequest request, CancellationToken ct);
    Task<RawMaterialSummary> UpdateRawMaterialAsync(Guid rawMaterialId, UpdateRawMaterialRequest request, CancellationToken ct);
    Task<IReadOnlyList<RawMaterialMovementSummary>> GetRawMaterialMovementsAsync(Guid rawMaterialId, CancellationToken ct);
    Task<RawMaterialMovementSummary> CreateRawMaterialMovementAsync(Guid rawMaterialId, CreateRawMaterialMovementRequest request, CancellationToken ct);
}
