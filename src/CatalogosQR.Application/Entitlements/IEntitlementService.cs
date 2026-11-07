namespace CatalogosQR.Application.Entitlements;

public interface IEntitlementService
{
    /// <summary>Returns a configured plan limit; negative values mean unlimited.</summary>
    Task<int> GetLimitAsync(string featureCode, CancellationToken cancellationToken);
}
