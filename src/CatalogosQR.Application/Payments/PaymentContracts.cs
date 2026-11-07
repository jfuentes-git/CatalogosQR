using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Payments;

public sealed class SubmitTransferRequest
{
    [Range(typeof(decimal), "0.01", "999999999999999")] public decimal Amount { get; init; }
    [Required, MaxLength(200)] public string Reference { get; init; } = string.Empty;
    public DateTime? TransferDateUtc { get; init; }
}

public sealed class ReviewPaymentRequest
{
    [Required] public bool? Approve { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
}

public sealed record PaymentReceipt(Guid PaymentId, string Status, Guid SubscriptionId, DateTime SubmittedAtUtc);
public sealed record PaymentReviewItem(Guid PaymentId, Guid TenantId, string BusinessName, decimal Amount, string Currency, string Reference, DateTime? TransferDateUtc, string Status, DateTime SubmittedAtUtc);
public sealed record PaymentReviewResult(Guid PaymentId, string PaymentStatus, Guid SubscriptionId, string SubscriptionStatus, DateTime? SubscriptionExpiresAtUtc);

public interface IManualPaymentService
{
    Task<PaymentReceipt> SubmitTransferAsync(SubmitTransferRequest request, CancellationToken ct);
    Task<IReadOnlyList<PaymentReviewItem>> GetPendingPaymentsAsync(CancellationToken ct);
    Task<PaymentReviewResult> ReviewAsync(Guid paymentId, ReviewPaymentRequest request, Guid actorUserId, CancellationToken ct);
}
