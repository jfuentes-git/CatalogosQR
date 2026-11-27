namespace CatalogosQR.Application.Entitlements;

public interface IEntitlementService
{
    /// <summary>Returns a configured plan limit; negative values mean unlimited.</summary>
    Task<int> GetLimitAsync(string featureCode, CancellationToken cancellationToken);
    Task<bool> HasActivePremiumAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<bool> HasActiveModuleAsync(Guid tenantId, string moduleCode, CancellationToken cancellationToken);
    Task<bool> IsProductWithinLimitAsync(Guid catalogId, Guid productId, CancellationToken cancellationToken);
    Task<PremiumAccessState> GetPremiumAccessStateAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<bool> IsPlatformAdminTenantAsync(Guid tenantId, CancellationToken cancellationToken);
}

public sealed record PremiumAccessState(bool HasAccess, bool IsInGracePeriod, DateTime? PaidThroughUtc, DateTime? GracePeriodEndsAtUtc);
