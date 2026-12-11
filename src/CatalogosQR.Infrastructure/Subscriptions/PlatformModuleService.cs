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
        var tenantId = tenant.TenantId.Value;
        var isPlatformAdminTenant = await entitlements.IsPlatformAdminTenantAsync(tenantId, ct);
        var activePlanId = await GetActivePaidPlanIdAsync(tenantId, ct);
        var allowedModuleIds = activePlanId.HasValue
            ? await db.PlanModules.AsNoTracking()
                .Where(x => x.SubscriptionPlanId == activePlanId.Value && x.IsAvailable)
                .Select(x => x.PlatformModuleId)
                .ToHashSetAsync(ct)
            : new HashSet<Guid>();

        var modules = await db.PlatformModules.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(ct);
        var output = new List<TenantModuleSummary>(modules.Count);
        foreach (var module in modules)
        {
            if (isPlatformAdminTenant)
            {
                output.Add(new TenantModuleSummary(module.Code, module.Name, PlatformModuleStatus.Active.ToString(), true, null, true));
                continue;
            }

            var subscription = await db.TenantModuleSubscriptions.AsNoTracking().Where(x => x.PlatformModuleId == module.Id)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
            var available = await entitlements.HasActiveModuleAsync(tenantId, module.Code, ct);
            var included = allowedModuleIds.Contains(module.Id);
            output.Add(new TenantModuleSummary(module.Code, module.Name, subscription?.Status.ToString() ?? "NotSubscribed", available, subscription?.EndsAtUtc, included));
        }
        return output;
    }

    public async Task<IReadOnlyList<TenantModuleSummary>> SaveCurrentTenantModulesAsync(SaveTenantModulesRequest request, Guid actorUserId, CancellationToken ct)
    {
        if (!tenant.TenantId.HasValue) throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var tenantId = tenant.TenantId.Value;

        var isOwnerOrAdmin = tenant.IsPlatformAdmin || await (from membership in db.TenantUsers.AsNoTracking()
                                    join role in db.DomainRoles.AsNoTracking() on membership.RoleId equals role.Id
                                    where membership.TenantId == tenantId && membership.UserId == actorUserId && membership.Status == 1 && (role.Code == "OWNER" || role.Code == "ADMIN")
                                    select membership.UserId).AnyAsync(ct);
        if (!isOwnerOrAdmin)
            throw new UnauthorizedAccessException("Solo el propietario o administrador puede configurar los módulos.");

        var activePlanId = await GetActivePaidPlanIdAsync(tenantId, ct);
        var allowedModuleIds = activePlanId.HasValue
            ? await db.PlanModules.AsNoTracking()
                .Where(x => x.SubscriptionPlanId == activePlanId.Value && x.IsAvailable)
                .Select(x => x.PlatformModuleId)
                .ToHashSetAsync(ct)
            : new HashSet<Guid>();

        var requestedCodes = (request.EnabledModuleCodes ?? [])
            .Select(x => x.Trim().ToUpperInvariant())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.Ordinal);

        var modules = await db.PlatformModules.Where(x => x.IsActive).ToListAsync(ct);
        foreach (var code in requestedCodes)
        {
            var match = modules.FirstOrDefault(m => m.Code == code)
                ?? throw new BusinessRuleException($"El módulo '{code}' no existe.");
            if (!allowedModuleIds.Contains(match.Id))
                throw new BusinessRuleException($"Tu plan actual no incluye el módulo {match.Name}.");
        }

        var now = DateTime.UtcNow;
        foreach (var module in modules)
        {
            if (!allowedModuleIds.Contains(module.Id)) continue;

            var row = await db.TenantModuleSubscriptions
                .Where(x => x.PlatformModuleId == module.Id)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync(ct);
            if (row is null)
            {
                row = new TenantModuleSubscription { TenantId = tenantId, PlatformModuleId = module.Id };
                db.TenantModuleSubscriptions.Add(row);
            }

            var enable = requestedCodes.Contains(module.Code);
            row.Status = enable ? PlatformModuleStatus.Active : PlatformModuleStatus.Suspended;
            if (enable)
            {
                if (row.StartedAtUtc == default) row.StartedAtUtc = now;
                row.EndsAtUtc = null;
            }
            row.GrantedByUserId = actorUserId;
            row.Reason = enable ? "Habilitado por el propietario/administrador." : "Deshabilitado por el propietario/administrador.";
            row.UpdatedAtUtc = now;
        }

        var activeSub = await db.Subscriptions.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && s.Status == SubscriptionStatus.Active && s.PlanCode != "FREE")
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(ct);
        if (activeSub is not null && activeSub.PendingPlanId.HasValue && activeSub.PendingStartsAtUtc <= now)
        {
            activeSub.PendingModules = string.Join(",", requestedCodes);
        }

        await db.SaveChangesAsync(ct);
        return await GetCurrentTenantSubscriptionsAsync(ct);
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
                           select new TenantPlanStatus(subscription.TenantId, plan.Id, plan.Code, plan.IsFree, subscription.Status,
                               subscription.CurrentPeriodEndUtc, subscription.GraceReviewExtendedUntilUtc, subscription.StartedAtUtc, subscription.CreatedAtUtc))
            .ToListAsync(ct);
        var plansByTenant = plans.GroupBy(x => x.TenantId).ToDictionary(x => x.Key, x => x.ToArray());
        var platformAdminTenantIds = await (from membership in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                                            join user in db.Users.AsNoTracking() on membership.UserId equals user.Id
                                            where tenantIds.Contains(membership.TenantId) && membership.Status == 1 && user.IsPlatformAdmin
                                            select membership.TenantId).Distinct().ToHashSetAsync(ct);
        var now = DateTime.UtcNow;
        var rows = new List<AdminModuleSubscriptionSummary>();
        foreach (var business in businesses)
        foreach (var module in modules)
        {
            if (platformAdminTenantIds.Contains(business.TenantId))
            {
                rows.Add(new AdminModuleSubscriptionSummary(business.TenantId, business.Name, module.Code, module.Name,
                    PlatformModuleStatus.Active.ToString(), null, "Acceso indefinido de superadministrador.",
                    true, "PREMIUM", SubscriptionStatus.Active.ToString(), null));
                continue;
            }

            var subscription = await db.TenantModuleSubscriptions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == business.TenantId && x.PlatformModuleId == module.Id)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
            var tenantPlans = plansByTenant.GetValueOrDefault(business.TenantId) ?? [];
            var premiumPlan = tenantPlans.Where(x => !x.IsFree && x.Status == SubscriptionStatus.Active &&
                    x.CurrentPeriodEndUtc.HasValue && (x.GraceReviewExtendedUntilUtc ?? x.CurrentPeriodEndUtc.Value.AddDays(5)) > now)
                .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefault();
            var currentPlan = premiumPlan ?? tenantPlans.Where(x => x.Status == SubscriptionStatus.Active &&
                    (x.IsFree || x.CurrentPeriodEndUtc.HasValue && x.CurrentPeriodEndUtc.Value > now))
                .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefault()
                ?? tenantPlans.OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefault();
            var currentPlanStatus = currentPlan is { IsFree: false, Status: SubscriptionStatus.Active } &&
                (!currentPlan.CurrentPeriodEndUtc.HasValue || (currentPlan.GraceReviewExtendedUntilUtc ?? currentPlan.CurrentPeriodEndUtc.Value.AddDays(5)) <= now)
                    ? SubscriptionStatus.Expired.ToString()
                    : currentPlan?.Status.ToString();
            var moduleAllowed = premiumPlan is not null && await db.PlanModules.AsNoTracking().AnyAsync(x => x.SubscriptionPlanId == premiumPlan.PlanId && x.PlatformModuleId == module.Id && x.IsAvailable, ct);
            rows.Add(new AdminModuleSubscriptionSummary(business.TenantId, business.Name, module.Code, module.Name,
                subscription?.Status.ToString() ?? "NotSubscribed", subscription?.EndsAtUtc, subscription?.Reason,
                moduleAllowed, currentPlan?.PlanCode, currentPlanStatus, currentPlan?.CurrentPeriodEndUtc));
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
        if (request.Active && !await IsModuleAvailableForCurrentPlanAsync(tenantId, module.Id, ct))
            throw new BusinessRuleException("El plan vigente no incluye este módulo.");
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

    private async Task<Guid?> GetActivePaidPlanIdAsync(Guid tenantId, CancellationToken ct)
    {
        if (await entitlements.IsPlatformAdminTenantAsync(tenantId, ct))
        {
            var now = DateTime.UtcNow;
            return await db.SubscriptionPlans.AsNoTracking()
                .Where(p => p.Code == "PREMIUM" && p.IsPublished && p.EffectiveFromUtc <= now &&
                            (!p.EffectiveToUtc.HasValue || p.EffectiveToUtc > now))
                .OrderByDescending(p => p.Version)
                .Select(p => (Guid?)p.Id)
                .FirstOrDefaultAsync(ct)
                ?? await db.SubscriptionPlans.AsNoTracking()
                    .Where(p => p.Code == "PREMIUM")
                    .OrderByDescending(p => p.Version)
                    .Select(p => (Guid?)p.Id)
                    .FirstOrDefaultAsync(ct);
        }

        var access = await entitlements.GetPremiumAccessStateAsync(tenantId, ct);
        if (access.HasAccess)
        {
            var utcNowPaid = DateTime.UtcNow;
            var paidId = await db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.Status == SubscriptionStatus.Active && s.PlanCode != "FREE")
                .OrderByDescending(s => s.StartedAtUtc)
                .Select(s => s.PendingPlanId.HasValue && s.PendingStartsAtUtc <= utcNowPaid
                    ? s.PendingPlanId
                    : (Guid?)s.SubscriptionPlanId)
                .FirstOrDefaultAsync(ct);
            if (paidId.HasValue) return paidId;
        }

        var utcNow = DateTime.UtcNow;
        return await db.SubscriptionPlans.AsNoTracking()
            .Where(p => p.Code == "FREE" && p.IsFree && p.IsPublished && p.EffectiveFromUtc <= utcNow &&
                        (!p.EffectiveToUtc.HasValue || p.EffectiveToUtc > utcNow))
            .OrderByDescending(p => p.Version)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<bool> IsModuleAvailableForCurrentPlanAsync(Guid tenantId, Guid moduleId, CancellationToken ct)
    {
        var planId = await GetActivePaidPlanIdAsync(tenantId, ct);
        return planId.HasValue && await db.PlanModules.AsNoTracking().AnyAsync(x => x.SubscriptionPlanId == planId.Value && x.PlatformModuleId == moduleId && x.IsAvailable, ct);
    }

    private sealed record TenantPlanStatus(Guid TenantId, Guid PlanId, string PlanCode, bool IsFree,
        CatalogosQR.Domain.Shared.SubscriptionStatus Status, DateTime? CurrentPeriodEndUtc, DateTime? GraceReviewExtendedUntilUtc,
        DateTime? StartedAtUtc, DateTime CreatedAtUtc);
}
