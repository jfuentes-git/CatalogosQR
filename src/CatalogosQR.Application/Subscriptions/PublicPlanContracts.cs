namespace CatalogosQR.Application.Subscriptions;

public sealed record PublicPlanSummary(string Code, string Name, int CatalogLimit, int CategoryLimit, int ProductLimit);

public interface IPublicPlanQueryService
{
    Task<IReadOnlyList<PublicPlanSummary>> GetPublishedPlansAsync(CancellationToken ct);
}
