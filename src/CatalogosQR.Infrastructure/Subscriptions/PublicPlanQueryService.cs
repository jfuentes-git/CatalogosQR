using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class PublicPlanQueryService(CatalogosQrDbContext db) : IPublicPlanQueryService
{
    public async Task<IReadOnlyList<PublicPlanSummary>> GetPublishedPlansAsync(CancellationToken ct)
    {
        var plans = await db.SubscriptionPlans.AsNoTracking().Where(x => x.IsPublished)
            .OrderBy(x => x.IsFree ? 0 : 1).ThenBy(x => x.Price).ThenByDescending(x => x.Version).ToListAsync(ct);
        var result = new List<PublicPlanSummary>(plans.Count);
        foreach (var plan in plans)
        {
            var moduleIds = await db.PlanModules.AsNoTracking().Where(x => x.SubscriptionPlanId == plan.Id && x.IsAvailable)
                .Select(x => x.PlatformModuleId).ToListAsync(ct);
            var modules = await db.PlatformModules.AsNoTracking().Where(x => moduleIds.Contains(x.Id)).Select(x => x.Code).ToListAsync(ct);
            result.Add(new PublicPlanSummary(plan.Code, plan.Name, plan.Price, plan.Currency, plan.CatalogLimit,
                plan.CategoryLimit, plan.ProductLimit, plan.UserLimit, modules, plan.CashRegisterLimit, plan.CustomerLimit));
        }
        return result;
    }
}
