using System.ComponentModel.DataAnnotations;
using CatalogosQR.Application.Orders;
using CatalogosQR.Domain.Commerce;

namespace CatalogosQR.Application.Cashier;

public sealed class RegisterCashPaymentRequest : IValidatableObject
{
    public CashPaymentMethod Method { get; init; }
    [Range(typeof(decimal), "0", "99999999")] public decimal AmountReceived { get; init; }
    [MaxLength(100)] public string? Reference { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
    [MaxLength(40)] public string? RegisterCode { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Method))
            yield return new ValidationResult("Selecciona un método de pago válido.", [nameof(Method)]);
    }
}

public sealed record CashPaymentSummary(
    Guid Id,
    Guid OrderId,
    string Method,
    decimal AmountDue,
    decimal AmountReceived,
    decimal ChangeGiven,
    string Currency,
    string? Reference,
    DateTime PaidAtUtc,
    Guid? CashierUserId,
    string? Note
);

public sealed record CashierOrderSummary(
    Guid Id,
    string OrderNumber,
    string Status,
    string PaymentStatus,
    string CustomerName,
    string CustomerPhone,
    string FulfillmentType,
    string? DeliveryAddress,
    string? TableNumber,
    string? Notes,
    string Currency,
    decimal Subtotal,
    DateTime PlacedAtUtc,
    DateTime? PaidAtUtc,
    CashPaymentSummary? Payment,
    IReadOnlyList<OrderItemSummary> Items,
    decimal DeliveryFee = 0,
    bool HasReservedStock = false
);

public sealed record CashMethodBreakdown(string Method, int Count, decimal TotalAmount);

public sealed class CloseCashCutRequest
{
    public DateOnly? Date { get; init; }
    [MaxLength(40)] public string? RegisterCode { get; init; }
    [Range(typeof(decimal), "0", "99999999")] public decimal InitialFloat { get; init; }
    [Range(typeof(decimal), "0", "99999999")] public decimal CountedCash { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
}

public sealed class OpenCashSessionRequest
{
    [MaxLength(40)] public string? RegisterCode { get; init; }
    [Range(typeof(decimal), "0", "99999999")] public decimal InitialFloat { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
}

public sealed class HandoverCashSessionRequest
{
    [Range(typeof(decimal), "0", "99999999")] public decimal? CountedCash { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
}

public sealed class CreateCashRegisterRequest
{
    [Required, MaxLength(100)] public string Name { get; init; } = string.Empty;
}

public sealed class UpdateCashRegisterRequest
{
    [Required, MaxLength(100)] public string Name { get; init; } = string.Empty;
    public bool IsActive { get; init; } = true;
}

public sealed class RegisterCashMovementRequest
{
    [Required] public CashRegisterMovementType MovementType { get; init; }
    [Range(typeof(decimal), "0.01", "99999999")] public decimal Amount { get; init; }
    [Required, MaxLength(80)] public string Reason { get; init; } = string.Empty;
    [MaxLength(500)] public string? Note { get; init; }
}

public sealed record CashRegisterMovementSummary(
    Guid Id,
    Guid CashRegisterCutId,
    string RegisterCode,
    string MovementType,
    decimal Amount,
    string Reason,
    string? Note,
    string Currency,
    DateTime OccurredAtUtc,
    string? ActorName
);

public sealed record CashRegisterSummary(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    int SortOrder,
    bool HasOpenSession,
    string? ActiveCashierName
);

public sealed record CashRegistersOverview(
    string PlanName,
    int RegisterLimit,
    int ActiveRegisters,
    int AvailableRegisters,
    IReadOnlyList<CashRegisterSummary> Registers
);

public sealed record CashRegisterCutSummary(
    Guid Id,
    string RegisterCode,
    string CutNumber,
    DateOnly CutDateLocal,
    string Status,
    Guid? PreviousCutId,
    DateTime OpenedAtUtc,
    string? OpenedByName,
    Guid? ActiveCashierUserId,
    string? ActiveCashierName,
    bool IsOwnedByCurrentUser,
    DateTime? HandoverAtUtc,
    string? HandoverFromName,
    string? HandoverNote,
    int PaidOrdersCount,
    decimal TotalPaidAmount,
    decimal SubtotalWithoutTax,
    decimal Tax16Included,
    decimal CashTotal,
    decimal CardTotal,
    decimal TransferTotal,
    decimal OtherTotal,
    decimal InitialFloat,
    decimal ExpectedCash,
    decimal CountedCash,
    decimal CashDifference,
    string Currency,
    DateTime? ClosedAtUtc,
    string? ClosedByName,
    string? Note,
    decimal? HandoverExpectedCash = null,
    decimal? HandoverCountedCash = null,
    decimal? HandoverCashDifference = null,
    decimal CashInTotal = 0,
    decimal CashOutTotal = 0,
    IReadOnlyList<CashRegisterMovementSummary>? Movements = null
);

public sealed record DailyCashCutSummary(
    DateTime DateUtc,
    int PaidOrdersCount,
    int UnpaidOrdersCount,
    decimal TotalPaidAmount,
    decimal SubtotalWithoutTax,
    decimal Tax16Included,
    decimal TotalCashReceived,
    decimal TotalCashChangeGiven,
    decimal NetCashInDrawer,
    IReadOnlyList<CashMethodBreakdown> ByMethod,
    string RegisterCode = "CAJA-1",
    bool IsRegisterClosed = false,
    CashRegisterCutSummary? ActiveOpenSession = null,
    CashRegisterCutSummary? LatestClosedCut = null,
    IReadOnlyList<CashRegisterCutSummary>? CutsHistory = null,
    int CurrentSessionPaidOrdersCount = 0,
    decimal CurrentSessionTotalPaidAmount = 0,
    decimal CurrentSessionNetCash = 0,
    decimal CurrentSessionCashInTotal = 0,
    decimal CurrentSessionCashOutTotal = 0,
    IReadOnlyList<CashRegisterMovementSummary>? CurrentSessionMovements = null
);

public interface ICashierService
{
    Task<IReadOnlyList<CashierOrderSummary>> GetOrdersAsync(OrderPaymentStatus? paymentStatus, string? search, CancellationToken ct);
    Task<CashierOrderSummary> RegisterPaymentAsync(Guid orderId, RegisterCashPaymentRequest request, CancellationToken ct);
    Task<DailyCashCutSummary> GetDailyCutAsync(DateOnly? date, string? registerCode, CancellationToken ct);
    Task<CashRegisterCutSummary> OpenSessionAsync(OpenCashSessionRequest request, CancellationToken ct);
    Task<CashRegisterCutSummary> HandoverSessionAsync(Guid sessionId, HandoverCashSessionRequest request, CancellationToken ct);
    Task<CashRegisterMovementSummary> RegisterMovementAsync(Guid sessionId, RegisterCashMovementRequest request, CancellationToken ct);
    Task<CashRegisterCutSummary> CloseDailyCutAsync(CloseCashCutRequest request, CancellationToken ct);
    Task<IReadOnlyList<CashRegisterCutSummary>> GetCutHistoryAsync(DateOnly? date, string? registerCode, CancellationToken ct);
    Task<CashRegistersOverview> GetRegistersOverviewAsync(CancellationToken ct);
    Task<CashRegisterSummary> CreateRegisterAsync(CreateCashRegisterRequest request, CancellationToken ct);
    Task<CashRegisterSummary> UpdateRegisterAsync(Guid registerId, UpdateCashRegisterRequest request, CancellationToken ct);
}
