using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Common;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Entitlements;

public sealed class PlanEntitlementService(CatalogosQrDbContext db, ITenantContext tenantContext) : IEntitlementService
{
    public async Task<int> GetLimitAsync(string featureCode, CancellationToken cancellationToken)
    {
        if (tenantContext.TenantId is null) throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var subscription = await db.Subscriptions.AsNoTracking()
            .Where(x => x.Status == SubscriptionStatus.Active)
            .OrderByDescending(x => x.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessRuleException("El negocio no tiene una suscripción activa.");
        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(x => x.Id == subscription.SubscriptionPlanId, cancellationToken);
        return featureCode switch
        {
            "catalogs.max" => plan.CatalogLimit,
            "categories.per_catalog.max" => plan.CategoryLimit,
            "products.per_catalog.max" => plan.ProductLimit,
            _ => throw new KeyNotFoundException($"La funcionalidad '{featureCode}' no está definida para el plan.")
        };
    }
}
