using CatalogosQR.Domain.Shared;

namespace CatalogosQR.Domain.Commerce;

public enum PlatformModuleStatus : byte { Pending = 0, Active = 1, Suspended = 2, Expired = 3, Canceled = 4 }
public enum InventoryMovementType : byte { Entry = 0, Exit = 1, Adjustment = 2, OrderDeduction = 3, OrderReturn = 4 }
public enum OrderStatus : byte { PendingConfirmation = 0, Accepted = 1, Rejected = 2, Preparing = 3, Ready = 4, Delivered = 5, Canceled = 6 }
public enum OrderFulfillmentType : byte { Delivery = 0, Pickup = 1, DineIn = 2 }

public sealed class PlatformModule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class TenantModuleSubscription : TenantEntity
{
    public Guid PlatformModuleId { get; set; }
    public PlatformModuleStatus Status { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public Guid? GrantedByUserId { get; set; }
    public string? Reason { get; set; }
}

public sealed class InventorySettings : TenantEntity
{
    public bool ControlStockEnabled { get; set; }
    public Guid? UpdatedByUserId { get; set; }
}

public sealed class InventoryItem : TenantEntity
{
    public Guid ProductId { get; set; }
    public decimal QuantityOnHand { get; set; }
    public string UnitCode { get; set; } = "pza";
    public decimal? ReorderLevel { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class InventoryMovement : TenantEntity
{
    public Guid InventoryItemId { get; set; }
    public InventoryMovementType MovementType { get; set; }
    public decimal QuantityChange { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public Guid? ActorUserId { get; set; }
    public Guid? OrderId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? Note { get; set; }
}

public sealed class Order : TenantEntity
{
    public Guid CatalogId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public OrderStatus Status { get; set; } = OrderStatus.PendingConfirmation;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public OrderFulfillmentType FulfillmentType { get; set; }
    public string? DeliveryAddress { get; set; }
    public string? TableNumber { get; set; }
    public string? Notes { get; set; }
    public string Currency { get; set; } = "MXN";
    public decimal Subtotal { get; set; }
    public DateTime PlacedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? StockDeductedAtUtc { get; set; }
    public DateTime? StockReturnedAtUtc { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public string? StatusNote { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class OrderItem : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string? SkuSnapshot { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public string? CustomerNote { get; set; }
}

public sealed class OrderStatusHistory : TenantEntity
{
    public Guid OrderId { get; set; }
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? Note { get; set; }
}

public sealed class BusinessNotification : TenantEntity
{
    public Guid UserId { get; set; }
    public Guid OrderId { get; set; }
    public string Type { get; set; } = "NEW_ORDER";
    public string Message { get; set; } = string.Empty;
    public DateTime? ReadAtUtc { get; set; }
}
