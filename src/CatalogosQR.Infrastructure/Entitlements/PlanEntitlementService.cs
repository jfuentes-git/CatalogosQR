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

    public async Task<bool> HasActivePremiumAsync(Guid tenantId, CancellationToken cancellationToken) =>
        (await GetPremiumAccessStateAsync(tenantId, cancellationToken)).HasAccess;

    public async Task<PremiumAccessState> GetPremiumAccessStateAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var candidates = await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                                join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                                where subscription.TenantId == tenantId && subscription.Status == SubscriptionStatus.Active && !plan.IsFree
                                orderby subscription.StartedAtUtc descending, subscription.CreatedAtUtc descending
                                select subscription.CurrentPeriodEndUtc)
            .ToListAsync(cancellationToken);

        var paidThrough = candidates.FirstOrDefault();
        if (!paidThrough.HasValue) return new PremiumAccessState(false, false, null, null);

        var graceEndsAt = paidThrough.Value.AddDays(GracePeriodDays);
        if (paidThrough.Value > now)
            return new PremiumAccessState(true, false, paidThrough, graceEndsAt);
        if (graceEndsAt > now)
            return new PremiumAccessState(true, true, paidThrough, graceEndsAt);
        return new PremiumAccessState(false, false, paidThrough, graceEndsAt);
    }

    public async Task<bool> HasActiveModuleAsync(Guid tenantId, string moduleCode, CancellationToken cancellationToken)
    {
        if (!await HasActivePremiumAsync(tenantId, cancellationToken)) return false;
        var now = DateTime.UtcNow;
        var moduleId = await db.PlatformModules.AsNoTracking()
            .Where(m => m.Code == moduleCode && m.IsActive)
            .Select(m => (Guid?)m.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (!moduleId.HasValue) return false;

        var subscription = await db.TenantModuleSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.PlatformModuleId == moduleId.Value)
            .OrderByDescending(s => s.UpdatedAtUtc).ThenByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        return subscription is { Status: PlatformModuleStatus.Active } &&
            (!subscription.EndsAtUtc.HasValue || subscription.EndsAtUtc.Value > now);
    }

    public async Task<int> GetLimitAsync(string featureCode, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var premiumState = await GetPremiumAccessStateAsync(tenantId, cancellationToken);
        var plan = premiumState.HasAccess
            ? await (from subscription in db.Subscriptions.AsNoTracking()
                     join candidate in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals candidate.Id
                     where subscription.Status == SubscriptionStatus.Active && !candidate.IsFree
                     orderby subscription.StartedAtUtc descending, subscription.CreatedAtUtc descending
                     select candidate).FirstOrDefaultAsync(cancellationToken)
            : null;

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
