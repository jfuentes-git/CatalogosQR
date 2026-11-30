using System.Data;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class SubscriptionService(CatalogosQrDbContext db, ITenantContext tenantContext, IEntitlementService entitlements) : ISubscriptionService
{
    public async Task<SubscriptionSummary?> GetCurrentAsync(CancellationToken ct)
    {
        RequireTenant();
        var item = await db.Subscriptions.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (await entitlements.IsPlatformAdminTenantAsync(tenantContext.TenantId!.Value, ct))
            return await BuildIndefinitePremiumSummaryAsync(item, ct);
        return item is null ? null : await ToSummaryAsync(item, ct);
    }

    public async Task<IReadOnlyList<SubscriptionHistoryItem>> GetHistoryAsync(CancellationToken ct)
    {
        RequireTenant();
        return await db.SubscriptionHistory.AsNoTracking().OrderByDescending(x => x.EffectiveAtUtc)
            .Select(x => new SubscriptionHistoryItem(x.Id, x.SubscriptionId, x.FromStatus.HasValue ? x.FromStatus.Value.ToString() : null, x.ToStatus.HasValue ? x.ToStatus.Value.ToString() : null, x.EffectiveAtUtc, x.ActorUserId, x.Reason)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AdminSubscriptionItem>> GetAdminListAsync(CancellationToken ct)
    {
        RequireAdmin();
        return await (from s in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                      join b in db.Businesses.IgnoreQueryFilters().AsNoTracking() on s.TenantId equals b.TenantId
                      orderby s.CreatedAtUtc descending
                      select new AdminSubscriptionItem(s.Id, s.TenantId, b.Name, s.PlanCode, s.Status.ToString(), s.StartedAtUtc, s.CurrentPeriodEndUtc)).ToListAsync(ct);
    }

    public async Task<SubscriptionSummary> ChangeStatusAsync(Guid subscriptionId, ChangeSubscriptionStatusRequest request, Guid actorUserId, CancellationToken ct)
    {
        RequireAdmin();
        if (!Enum.TryParse<SubscriptionStatus>(request.Status, true, out var next) ||
            next is not (SubscriptionStatus.Active or SubscriptionStatus.Suspended or SubscriptionStatus.Canceled or SubscriptionStatus.Expired))
            throw new BusinessRuleException("El superadministrador puede suspender, habilitar una suscripción suspendida vigente, cancelar o marcar como vencida una suscripción.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == subscriptionId, ct) ?? throw new KeyNotFoundException("Suscripción no encontrada.");
        if (subscription.Status is SubscriptionStatus.Canceled or SubscriptionStatus.Expired)
            throw new BusinessRuleException("La suscripción ya está cerrada.");

        var previous = subscription.Status;
        if (previous == next)
            throw new BusinessRuleException("La suscripción ya se encuentra en ese estado.");

        var now = DateTime.UtcNow;
        if (next == SubscriptionStatus.Active)
        {
            if (previous != SubscriptionStatus.Suspended)
                throw new BusinessRuleException("Solo se puede habilitar manualmente una suscripción que esté suspendida; para nuevas activaciones se requiere un pago verificado.");
            if (subscription.CurrentPeriodEndUtc.HasValue && subscription.CurrentPeriodEndUtc.Value <= now)
                throw new BusinessRuleException("La suscripción ya superó su fecha de vencimiento; requiere un nuevo pago verificado para reactivarse.");
        }

        subscription.Status = next;
        if (next is SubscriptionStatus.Canceled or SubscriptionStatus.Expired) subscription.EndedAtUtc = now;
        subscription.UpdatedAtUtc = now;
        var defaultReason = next == SubscriptionStatus.Active
            ? "Reactivación de suscripción suspendida por superadministrador."
            : "Cambio manual por superadministrador.";
        db.SubscriptionHistory.Add(new SubscriptionHistory
        {
            TenantId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            EventType = 4,
            FromStatus = previous,
            ToStatus = next,
            EffectiveAtUtc = now,
            ActorUserId = actorUserId,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? defaultReason : request.Reason.Trim()
        });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return await ToSummaryAsync(subscription, ct);
    }

    private void RequireTenant()
    {
        if (tenantContext.TenantId is null) throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
    }

    private void RequireAdmin()
    {
        if (!tenantContext.IsPlatformAdmin) throw new UnauthorizedAccessException();
    }

    private async Task<SubscriptionSummary> BuildIndefinitePremiumSummaryAsync(Subscription? existing, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var premiumPlan = await db.SubscriptionPlans.AsNoTracking()
            .Where(p => p.Code == "PREMIUM" && p.IsPublished && p.EffectiveFromUtc <= now &&
                        (!p.EffectiveToUtc.HasValue || p.EffectiveToUtc > now))
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(ct)
            ?? await db.SubscriptionPlans.AsNoTracking()
                .Where(p => p.Code == "PREMIUM")
                .OrderByDescending(p => p.Version)
                .FirstAsync(ct);

        return new SubscriptionSummary(
            existing?.Id ?? Guid.Empty,
            premiumPlan.Code,
            premiumPlan.Version,
            SubscriptionStatus.Active.ToString(),
            existing?.StartedAtUtc ?? now,
            existing?.CurrentPeriodStartUtc ?? now,
            null,
            premiumPlan.CatalogLimit,
            premiumPlan.CategoryLimit,
            premiumPlan.ProductLimit,
            premiumPlan.Code,
            true,
            false,
            null,
            premiumPlan.Price,
            premiumPlan.Currency,
            premiumPlan.UserLimit,
            0);
    }

    private async Task<SubscriptionSummary> ToSummaryAsync(Subscription x, CancellationToken ct)
    {
        if (await entitlements.IsPlatformAdminTenantAsync(x.TenantId, ct))
            return await BuildIndefinitePremiumSummaryAsync(x, ct);

        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(p => p.Id == x.SubscriptionPlanId, ct);
        var access = await entitlements.GetPremiumAccessStateAsync(x.TenantId, ct);
        var isPremiumPlan = !plan.IsFree;
        var pendingPlanStarted = x.PendingPlanId.HasValue && x.PendingStartsAtUtc <= DateTime.UtcNow;
        var effectivePlan = pendingPlanStarted
            ? await db.SubscriptionPlans.AsNoTracking().SingleAsync(p => p.Id == x.PendingPlanId!.Value, ct)
            : plan;
        var displayedPeriodEnd = pendingPlanStarted ? x.PendingEndsAtUtc : x.CurrentPeriodEndUtc;
        var status = x.Status.ToString();
        if (isPremiumPlan && !access.HasAccess)
        {
            effectivePlan = await db.SubscriptionPlans.AsNoTracking()
                .Where(p => p.Code == "FREE" && p.IsFree && p.IsPublished && p.EffectiveFromUtc <= DateTime.UtcNow &&
                            (!p.EffectiveToUtc.HasValue || p.EffectiveToUtc > DateTime.UtcNow))
                .OrderByDescending(p => p.Version).FirstAsync(ct);
            if (x.Status == SubscriptionStatus.Active && x.CurrentPeriodEndUtc.HasValue && x.CurrentPeriodEndUtc.Value <= DateTime.UtcNow)
                status = SubscriptionStatus.Expired.ToString();
        }

        return new SubscriptionSummary(x.Id, x.PlanCode, x.PlanVersion, status, x.StartedAtUtc,
            pendingPlanStarted ? x.PendingStartsAtUtc : x.CurrentPeriodStartUtc, displayedPeriodEnd, effectivePlan.CatalogLimit,
            effectivePlan.CategoryLimit, effectivePlan.ProductLimit,
            access.HasAccess ? plan.Code : effectivePlan.Code, access.HasAccess, access.IsInGracePeriod,
            access.GracePeriodEndsAtUtc, effectivePlan.Price, effectivePlan.Currency, effectivePlan.UserLimit,
            access.IsInGracePeriod && access.GracePeriodEndsAtUtc.HasValue
                ? Math.Max(0, (int)Math.Ceiling((access.GracePeriodEndsAtUtc.Value - DateTime.UtcNow).TotalDays)) : 0);
    }
}
