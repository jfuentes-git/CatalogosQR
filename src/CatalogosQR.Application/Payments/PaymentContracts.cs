using System.ComponentModel.DataAnnotations;
using CatalogosQR.Domain.Shared;

namespace CatalogosQR.Application.Payments;

public sealed class SubmitTransferRequest
{
    [Range(typeof(decimal), "0.01", "999999999999999")] public decimal Amount { get; init; }
    [Required, MaxLength(60)] public string PlanCode { get; init; } = string.Empty;
    public string[] Modules { get; init; } = [];
    [Required, MaxLength(200)] public string Reference { get; init; } = string.Empty;
    public DateTime? TransferDateUtc { get; init; }
}

public sealed class ReviewPaymentRequest
{
    [Required] public bool? Approve { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
}

public sealed record PaymentReceipt(Guid PaymentId, string Status, Guid SubscriptionId, DateTime SubmittedAtUtc, decimal AmountUsd = 0, decimal AmountMxn = 0, decimal ExchangeRate = 0, DateTime? ExtendedGraceEndsAtUtc = null);
public sealed record PaymentReviewItem(Guid PaymentId, Guid TenantId, string BusinessName, decimal Amount, string Currency, string Reference, DateTime? TransferDateUtc, string Status, DateTime SubmittedAtUtc, string? TargetPlanCode = null, decimal? AmountUsd = null, decimal? ExchangeRate = null, DateOnly? ExchangeRateDate = null, string? SelectedModules = null);
public sealed record PaymentReviewResult(Guid PaymentId, string PaymentStatus, Guid SubscriptionId, string SubscriptionStatus, DateTime? SubscriptionExpiresAtUtc);
public sealed record TenantPaymentItem(
    Guid Id,
    decimal Amount,
    string Currency,
    decimal? AmountUsd,
    decimal? ExchangeRate,
    DateOnly? ExchangeRateDate,
    string? TargetPlanCode,
    string? SelectedModules,
    string Method,
    string Provider,
    string Status,
    DateTime SubmittedAtUtc,
    DateTime? PaidAtUtc,
    string? Reference,
    string? ExternalPaymentId,
    string? FailureReason,
    string? ValidationNote
);
public sealed class CreateMercadoPagoRequest
{
    [Required, MaxLength(60)] public string PlanCode { get; init; } = string.Empty;
    public string[] Modules { get; init; } = [];
    [Range(typeof(decimal), "0.00", "999999999999999")] public decimal Amount { get; init; }
    public string? Concept { get; init; }
    [Required] public PaymentMethod Method { get; init; }
    [Required, EmailAddress, MaxLength(254)] public string PayerEmail { get; init; } = string.Empty;
}
public sealed record CheckoutPaymentResult(Guid PaymentId, string Status, string? CheckoutUrl, string? ExternalReference, DateTime? ExpiresAtUtc);
public sealed record PaymentWebhookData(string? Id);
public sealed record PaymentWebhookRequest(string? Id, string? Type, string? Action, PaymentWebhookData? Data = null, string? DataId = null);

public interface IManualPaymentService
{
    Task<PaymentReceipt> SubmitTransferAsync(SubmitTransferRequest request, CancellationToken ct);
    Task<IReadOnlyList<PaymentReviewItem>> GetPendingPaymentsAsync(CancellationToken ct);
    Task<PaymentReviewResult> ReviewAsync(Guid paymentId, ReviewPaymentRequest request, Guid actorUserId, CancellationToken ct);
    Task<IReadOnlyList<TenantPaymentItem>> GetTenantPaymentHistoryAsync(CancellationToken ct);
}
public interface IMercadoPagoPaymentService
{
    Task<CheckoutPaymentResult> CreateAsync(CreateMercadoPagoRequest request, CancellationToken ct);
    Task ProcessWebhookAsync(PaymentWebhookRequest request, CancellationToken ct);
}
