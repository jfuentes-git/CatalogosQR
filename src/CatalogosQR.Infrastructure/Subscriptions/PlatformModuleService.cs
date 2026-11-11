using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Orders;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class PlatformModuleService(CatalogosQrDbContext db, IEntitlementService entitlements, ITenantContext tenant) : IPlatformModuleService
{
    public async Task<IReadOnlyList<TenantModuleSummary>> GetCurrentTenantSubscriptionsAsync(CancellationToken ct)
    {
        if (!tenant.TenantId.HasValue) throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var premium = await entitlements.HasActivePremiumAsync(tenant.TenantId.Value, ct);
        var modules = await db.PlatformModules.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(ct);
        var output = new List<TenantModuleSummary>(modules.Count);
        foreach (var module in modules)
        {
            var subscription = await db.TenantModuleSubscriptions.AsNoTracking().Where(x => x.PlatformModuleId == module.Id)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
            var available = premium && subscription?.Status == PlatformModuleStatus.Active &&
                (!subscription.EndsAtUtc.HasValue || subscription.EndsAtUtc > DateTime.UtcNow);
            output.Add(new TenantModuleSummary(module.Code, module.Name, subscription?.Status.ToString() ?? "NotSubscribed", available, subscription?.EndsAtUtc));
        }
        return output;
    }

    public async Task<IReadOnlyList<AdminModuleSubscriptionSummary>> GetSubscriptionsAsync(Guid? tenantId, CancellationToken ct)
    {
        var businesses = await db.Businesses.IgnoreQueryFilters().AsNoTracking()
            .Where(x => !tenantId.HasValue || x.TenantId == tenantId.Value)
            .Select(x => new { x.TenantId, x.Name }).OrderBy(x => x.Name).ToListAsync(ct);
        var modules = await db.PlatformModules.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(ct);
        var tenantIds = businesses.Select(x => x.TenantId).ToArray();
        var plans = await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                           join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                           where tenantIds.Contains(subscription.TenantId)
                           select new TenantPlanStatus(subscription.TenantId, plan.Code, plan.IsFree, subscription.Status,
                               subscription.CurrentPeriodEndUtc, subscription.StartedAtUtc, subscription.CreatedAtUtc))
            .ToListAsync(ct);
        var plansByTenant = plans.GroupBy(x => x.TenantId).ToDictionary(x => x.Key, x => x.ToArray());
        var now = DateTime.UtcNow;
        var rows = new List<AdminModuleSubscriptionSummary>();
        foreach (var business in businesses)
        foreach (var module in modules)
        {
            var subscription = await db.TenantModuleSubscriptions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == business.TenantId && x.PlatformModuleId == module.Id)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
            var tenantPlans = plansByTenant.GetValueOrDefault(business.TenantId) ?? [];
            var premiumPlan = tenantPlans.Where(x => !x.IsFree && x.Status == SubscriptionStatus.Active &&
                    x.CurrentPeriodEndUtc.HasValue && x.CurrentPeriodEndUtc.Value > now)
                .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefault();
            var currentPlan = premiumPlan ?? tenantPlans.Where(x => x.Status == SubscriptionStatus.Active &&
                    (x.IsFree || x.CurrentPeriodEndUtc.HasValue && x.CurrentPeriodEndUtc.Value > now))
                .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefault()
                ?? tenantPlans.OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefault();
            var currentPlanStatus = currentPlan is { IsFree: false, Status: SubscriptionStatus.Active } &&
                (!currentPlan.CurrentPeriodEndUtc.HasValue || currentPlan.CurrentPeriodEndUtc.Value <= now)
                    ? SubscriptionStatus.Expired.ToString()
                    : currentPlan?.Status.ToString();
            rows.Add(new AdminModuleSubscriptionSummary(business.TenantId, business.Name, module.Code, module.Name,
                subscription?.Status.ToString() ?? "NotSubscribed", subscription?.EndsAtUtc, subscription?.Reason,
                premiumPlan is not null, currentPlan?.PlanCode, currentPlanStatus, currentPlan?.CurrentPeriodEndUtc));
        }
        return rows;
    }

    public async Task<AdminModuleSubscriptionSummary> SetSubscriptionAsync(Guid tenantId, string moduleCode,
        SetModuleSubscriptionRequest request, Guid actorUserId, CancellationToken ct)
    {
        var module = await db.PlatformModules.SingleOrDefaultAsync(x => x.Code == moduleCode.ToUpperInvariant() && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Módulo no encontrado.");
        var business = await db.Businesses.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? throw new KeyNotFoundException("Negocio no encontrado.");
        if (request.Active && !await entitlements.HasActivePremiumAsync(tenantId, ct))
            throw new BusinessRuleException("El negocio requiere una suscripción Premium vigente para activar módulos adicionales.");
        if (request.EndsAtUtc.HasValue && request.EndsAtUtc.Value <= DateTime.UtcNow)
            throw new BusinessRuleException("La fecha de vencimiento debe estar en el futuro.");

        var subscription = await db.TenantModuleSubscriptions.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId && x.PlatformModuleId == module.Id)
            .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (subscription is null)
        {
            subscription = new TenantModuleSubscription { TenantId = tenantId, PlatformModuleId = module.Id };
            db.TenantModuleSubscriptions.Add(subscription);
        }
        subscription.Status = request.Active ? PlatformModuleStatus.Active : PlatformModuleStatus.Suspended;
        subscription.StartedAtUtc = request.Active ? DateTime.UtcNow : subscription.StartedAtUtc;
        subscription.EndsAtUtc = request.EndsAtUtc;
        subscription.GrantedByUserId = actorUserId;
        subscription.Reason = request.Reason?.Trim();
        subscription.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await GetSubscriptionsAsync(tenantId, ct)).Single(x => x.ModuleCode == module.Code);
    }

    private sealed record TenantPlanStatus(Guid TenantId, string PlanCode, bool IsFree,
        CatalogosQR.Domain.Shared.SubscriptionStatus Status, DateTime? CurrentPeriodEndUtc,
        DateTime? StartedAtUtc, DateTime CreatedAtUtc);
}
