using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class PublicPlanQueryService(CatalogosQrDbContext db) : IPublicPlanQueryService
{
    public async Task<IReadOnlyList<PublicPlanSummary>> GetPublishedPlansAsync(CancellationToken ct) =>
        await db.SubscriptionPlans.AsNoTracking().Where(x => x.IsPublished)
            .OrderBy(x => x.IsFree ? 0 : 1).ThenBy(x => x.Code).ThenByDescending(x => x.Version)
            .Select(x => new PublicPlanSummary(x.Code, x.Name, x.CatalogLimit, x.CategoryLimit, x.ProductLimit))
            .ToListAsync(ct);
}
