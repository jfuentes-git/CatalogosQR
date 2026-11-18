using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Subscriptions;

public sealed record SubscriptionSummary(Guid Id, string PlanCode, int PlanVersion, string Status, DateTime? StartedAtUtc, DateTime? CurrentPeriodStartUtc, DateTime? CurrentPeriodEndUtc, int CatalogLimit, int CategoryLimit, int ProductLimit, string? EffectivePlanCode = null, bool HasPremiumAccess = false, bool IsInGracePeriod = false, DateTime? GracePeriodEndsAtUtc = null, decimal Price = 0, string Currency = "MXN", int UserLimit = 1, int GraceDaysRemaining = 0);
public sealed record SubscriptionHistoryItem(Guid Id, Guid SubscriptionId, string? FromStatus, string? ToStatus, DateTime EffectiveAtUtc, Guid? ActorUserId, string? Reason);
public sealed record AdminSubscriptionItem(Guid Id, Guid TenantId, string BusinessName, string PlanCode, string Status, DateTime? StartedAtUtc, DateTime? CurrentPeriodEndUtc);

public sealed class ChangeSubscriptionStatusRequest
{
    [Required] public string Status { get; init; } = string.Empty;
    [MaxLength(500)] public string? Reason { get; init; }
}

public interface ISubscriptionService
{
    Task<SubscriptionSummary?> GetCurrentAsync(CancellationToken ct);
    Task<IReadOnlyList<SubscriptionHistoryItem>> GetHistoryAsync(CancellationToken ct);
    Task<IReadOnlyList<AdminSubscriptionItem>> GetAdminListAsync(CancellationToken ct);
    Task<SubscriptionSummary> ChangeStatusAsync(Guid subscriptionId, ChangeSubscriptionStatusRequest request, Guid actorUserId, CancellationToken ct);
}
