using CatalogosQR.Domain.Shared;

namespace CatalogosQR.Domain.Commerce;

public enum PlatformModuleStatus : byte { Pending = 0, Active = 1, Suspended = 2, Expired = 3, Canceled = 4 }
public enum InventoryMovementType : byte { Entry = 0, Exit = 1, Adjustment = 2, OrderDeduction = 3, OrderReturn = 4, OrderReserve = 5, OrderRelease = 6 }
public enum RawMaterialMovementType : byte { Purchase = 0, ProductionOut = 1, Waste = 2, Adjustment = 3 }
public enum OrderStatus : byte { PendingConfirmation = 0, Accepted = 1, Rejected = 2, Preparing = 3, Ready = 4, Delivered = 5, Canceled = 6 }
public enum OrderFulfillmentType : byte { Delivery = 0, Pickup = 1, DineIn = 2 }
public enum OrderPaymentStatus : byte { Unpaid = 0, Paid = 1 }
public enum CashPaymentMethod : byte { Cash = 0, CardTerminal = 1, BankTransfer = 2, Other = 3 }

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
    public decimal QuantityReserved { get; set; }
    public string UnitCode { get; set; } = "pza";
    public decimal? ReorderLevel { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class RawMaterial : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Sku { get; set; }
    public string? Category { get; set; }
    public string UnitCode { get; set; } = "kg";
    public decimal QuantityOnHand { get; set; }
    public decimal? ReorderLevel { get; set; }
    public decimal? UnitCost { get; set; }
    public string Currency { get; set; } = "MXN";
    public string? SupplierName { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class RawMaterialMovement : TenantEntity
{
    public Guid RawMaterialId { get; set; }
    public RawMaterialMovementType MovementType { get; set; }
    public decimal QuantityChange { get; set; }
    public decimal? UnitCostSnapshot { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? Note { get; set; }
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
    public decimal DeliveryFee { get; set; }
    public decimal? DeliveryDistanceKm { get; set; }
    public decimal Subtotal { get; set; }
    public DateTime PlacedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? StockReservedAtUtc { get; set; }
    public DateTime? StockDeductedAtUtc { get; set; }
    public DateTime? StockReturnedAtUtc { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public string? StatusNote { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public OrderPaymentStatus PaymentStatus { get; set; } = OrderPaymentStatus.Unpaid;
    public DateTime? PaidAtUtc { get; set; }
    public Guid? CustomerId { get; set; }
}

public sealed class Customer : TenantEntity
{
    public Guid BusinessId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? NormalizedPhone { get; set; }
    public string? Email { get; set; }
    public string? DeliveryAddress { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsGeneralPublic { get; set; }
    public DateTime? LastOrderAtUtc { get; set; }
}

public sealed class OrderCashPayment : TenantEntity
{
    public Guid OrderId { get; set; }
    public CashPaymentMethod Method { get; set; }
    public decimal AmountDue { get; set; }
    public decimal AmountReceived { get; set; }
    public decimal ChangeGiven { get; set; }
    public string Currency { get; set; } = "MXN";
    public string? Reference { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public Guid? CashierUserId { get; set; }
    public Guid? CashRegisterCutId { get; set; }
    public string? Note { get; set; }
}

public enum CashRegisterCutStatus : byte { Open = 0, Closed = 1 }

public sealed class CashRegisterCut : TenantEntity
{
    public string RegisterCode { get; set; } = "CAJA-1";
    public string CutNumber { get; set; } = string.Empty;
    public DateOnly CutDateLocal { get; set; }
    public CashRegisterCutStatus Status { get; set; } = CashRegisterCutStatus.Open;
    public Guid? PreviousCutId { get; set; }
    public DateTime OpenedAtUtc { get; set; }
    public Guid? OpenedByUserId { get; set; }
    public string? OpenedByName { get; set; }
    public Guid? ActiveCashierUserId { get; set; }
    public string? ActiveCashierName { get; set; }
    public DateTime? HandoverAtUtc { get; set; }
    public string? HandoverFromName { get; set; }
    public string? HandoverNote { get; set; }
    public decimal? HandoverExpectedCash { get; set; }
    public decimal? HandoverCountedCash { get; set; }
    public decimal? HandoverCashDifference { get; set; }
    public int PaidOrdersCount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal SubtotalWithoutTax { get; set; }
    public decimal Tax16Included { get; set; }
    public decimal CashTotal { get; set; }
    public decimal CardTotal { get; set; }
    public decimal TransferTotal { get; set; }
    public decimal OtherTotal { get; set; }
    public decimal InitialFloat { get; set; }
    public decimal CashInTotal { get; set; }
    public decimal CashOutTotal { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal CountedCash { get; set; }
    public decimal CashDifference { get; set; }
    public string Currency { get; set; } = "MXN";
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public string? ClosedByName { get; set; }
    public string? Note { get; set; }
}

public enum CashRegisterMovementType : byte { CashIn = 1, CashOut = 2 }

public sealed class CashRegisterMovement : TenantEntity
{
    public Guid CashRegisterCutId { get; set; }
    public string RegisterCode { get; set; } = "CAJA-1";
    public CashRegisterMovementType MovementType { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string Currency { get; set; } = "MXN";
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
}

public sealed class CashRegister : TenantEntity
{
    public string Code { get; set; } = "CAJA-1";
    public string Name { get; set; } = "Caja Principal";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; } = 1;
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
