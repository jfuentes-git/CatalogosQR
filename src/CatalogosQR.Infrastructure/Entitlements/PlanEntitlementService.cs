using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Common;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CatalogosQR.Infrastructure.Entitlements;

public sealed class PlanEntitlementService(
    CatalogosQrDbContext db,
    ITenantContext tenantContext,
    IOptions<SubscriptionEntitlementOptions> options) : IEntitlementService
{
    private int GracePeriodDays => options.Value.GracePeriodDays >= 0
        ? options.Value.GracePeriodDays
        : throw new InvalidOperationException("Subscriptions:GracePeriodDays no puede ser negativo.");

    public Task<bool> IsPlatformAdminTenantAsync(Guid tenantId, CancellationToken cancellationToken) =>
        (from membership in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
         join user in db.Users.AsNoTracking() on membership.UserId equals user.Id
         where membership.TenantId == tenantId && membership.Status == 1 && user.IsPlatformAdmin
         select membership.UserId).AnyAsync(cancellationToken);

    private async Task<SubscriptionPlan> GetPublishedPremiumPlanAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return await db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.Code == "PREMIUM" && x.IsPublished && x.EffectiveFromUtc <= now &&
                        (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > now))
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await db.SubscriptionPlans.AsNoTracking()
                .Where(x => x.Code == "PREMIUM")
                .OrderByDescending(x => x.Version)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessRuleException("No está configurado un plan Premium vigente.");
    }

    public async Task<bool> HasActivePremiumAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (await IsPlatformAdminTenantAsync(tenantId, cancellationToken)) return true;

        var state = await GetPremiumAccessStateAsync(tenantId, cancellationToken);
        if (!state.HasAccess) return false;
        return await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                      join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                      where subscription.TenantId == tenantId && subscription.Status == SubscriptionStatus.Active && plan.Code == "PREMIUM"
                      select subscription.Id).AnyAsync(cancellationToken);
    }

    public async Task<PremiumAccessState> GetPremiumAccessStateAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (await IsPlatformAdminTenantAsync(tenantId, cancellationToken))
            return new PremiumAccessState(true, false, null, null);

        var now = DateTime.UtcNow;
        var candidates = await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                                join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                                where subscription.TenantId == tenantId && subscription.Status == SubscriptionStatus.Active && !plan.IsFree
                                orderby subscription.StartedAtUtc descending, subscription.CreatedAtUtc descending
                                select new { subscription.CurrentPeriodEndUtc, subscription.GraceReviewExtendedUntilUtc, subscription.PendingStartsAtUtc, subscription.PendingEndsAtUtc })
            .ToListAsync(cancellationToken);

        var current = candidates.FirstOrDefault();
        if (current is null) return new PremiumAccessState(false, false, null, null);
        var pendingPeriodStarted = current.PendingStartsAtUtc.HasValue && current.PendingStartsAtUtc.Value <= now && current.PendingEndsAtUtc.HasValue;
        var paidThrough = pendingPeriodStarted ? current.PendingEndsAtUtc : current.CurrentPeriodEndUtc;
        if (!paidThrough.HasValue) return new PremiumAccessState(false, false, null, null);

        var graceEndsAt = pendingPeriodStarted ? paidThrough.Value.AddDays(GracePeriodDays) : current.GraceReviewExtendedUntilUtc ?? paidThrough.Value.AddDays(GracePeriodDays);
        if (paidThrough.Value > now)
            return new PremiumAccessState(true, false, paidThrough, graceEndsAt);
        if (graceEndsAt > now)
            return new PremiumAccessState(true, true, paidThrough, graceEndsAt);
        return new PremiumAccessState(false, false, paidThrough, graceEndsAt);
    }

    public async Task<bool> HasActiveModuleAsync(Guid tenantId, string moduleCode, CancellationToken cancellationToken)
    {
        if (await IsPlatformAdminTenantAsync(tenantId, cancellationToken))
        {
            return await db.PlatformModules.AsNoTracking()
                .AnyAsync(m => m.Code == moduleCode && m.IsActive, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var moduleId = await db.PlatformModules.AsNoTracking()
            .Where(m => m.Code == moduleCode && m.IsActive)
            .Select(m => (Guid?)m.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (!moduleId.HasValue) return false;

        var hasPaidAccess = (await GetPremiumAccessStateAsync(tenantId, cancellationToken)).HasAccess;
        var effectivePlanId = hasPaidAccess
            ? await db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.Status == SubscriptionStatus.Active && s.PlanCode != "FREE")
                .OrderByDescending(s => s.StartedAtUtc).Select(s => new { s.SubscriptionPlanId, s.PendingPlanId, s.PendingStartsAtUtc })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        Guid? planId;
        if (effectivePlanId is not null)
        {
            planId = effectivePlanId.PendingPlanId.HasValue && effectivePlanId.PendingStartsAtUtc <= now
                ? effectivePlanId.PendingPlanId
                : effectivePlanId.SubscriptionPlanId;
        }
        else
        {
            planId = await db.SubscriptionPlans.AsNoTracking()
                .Where(x => x.Code == "FREE" && x.IsFree && x.IsPublished && x.EffectiveFromUtc <= now &&
                            (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > now))
                .OrderByDescending(x => x.Version)
                .Select(x => (Guid?)x.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var planIsAvailable = planId.HasValue && await db.PlanModules.AsNoTracking().AnyAsync(x => x.SubscriptionPlanId == planId.Value && x.PlatformModuleId == moduleId.Value && x.IsAvailable, cancellationToken);
        if (!planIsAvailable) return false;

        var pendingSelected = effectivePlanId?.PendingPlanId.HasValue == true && effectivePlanId.PendingStartsAtUtc <= now;
        if (pendingSelected)
        {
            var pendingModules = await db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.Status == SubscriptionStatus.Active && x.PendingStartsAtUtc <= now)
                .Select(x => x.PendingModules).FirstOrDefaultAsync(cancellationToken);
            return (pendingModules ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(moduleCode, StringComparer.OrdinalIgnoreCase);
        }

        var subscription = await db.TenantModuleSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.PlatformModuleId == moduleId.Value)
            .OrderByDescending(s => s.UpdatedAtUtc).ThenByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        return subscription is { Status: PlatformModuleStatus.Active } && (!subscription.EndsAtUtc.HasValue || subscription.EndsAtUtc.Value > now);
    }

    public async Task<int> GetLimitAsync(string featureCode, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        SubscriptionPlan? plan;
        if (await IsPlatformAdminTenantAsync(tenantId, cancellationToken))
        {
            plan = await GetPublishedPremiumPlanAsync(cancellationToken);
        }
        else
        {
            var premiumState = await GetPremiumAccessStateAsync(tenantId, cancellationToken);
            var activeSubscription = premiumState.HasAccess
                ? await db.Subscriptions.AsNoTracking().Where(x => x.Status == SubscriptionStatus.Active && x.PlanCode != "FREE")
                    .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc)
                    .Select(x => new { x.SubscriptionPlanId, x.PendingPlanId, x.PendingStartsAtUtc }).FirstOrDefaultAsync(cancellationToken)
                : null;
            var planId = activeSubscription?.PendingPlanId.HasValue == true && activeSubscription.PendingStartsAtUtc <= DateTime.UtcNow
                ? activeSubscription.PendingPlanId : activeSubscription?.SubscriptionPlanId;
            plan = planId.HasValue ? await db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(x => x.Id == planId.Value, cancellationToken) : null;
        }

        plan ??= await db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.Code == "FREE" && x.IsFree && x.IsPublished && x.EffectiveFromUtc <= DateTime.UtcNow &&
                        (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > DateTime.UtcNow))
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessRuleException("No está configurado un plan gratuito vigente.");

        return featureCode switch
        {
            "catalogs.max" => plan.CatalogLimit,
            "categories.per_catalog.max" => plan.CategoryLimit,
            "products.per_catalog.max" => plan.ProductLimit,
            "raw_materials.max" => plan.RawMaterialLimit,
            "users.max" => plan.UserLimit,
            "cash_registers.max" => plan.CashRegisterLimit,
            "customers.max" => plan.CustomerLimit,
            _ => throw new KeyNotFoundException($"La funcionalidad '{featureCode}' no está definida para el plan.")
        };
    }

    public async Task<bool> IsProductWithinLimitAsync(Guid catalogId, Guid productId, CancellationToken cancellationToken)
    {
        var limit = await GetLimitAsync("products.per_catalog.max", cancellationToken);
        if (limit < 0) return true;
        var orderedIds = await db.Products.AsNoTracking()
            .Where(x => x.CatalogId == catalogId && x.Status != ProductStatus.Archived)
            .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        var index = orderedIds.IndexOf(productId);
        if (index < 0) throw new KeyNotFoundException("Producto no encontrado.");
        return index < limit;
    }
}
