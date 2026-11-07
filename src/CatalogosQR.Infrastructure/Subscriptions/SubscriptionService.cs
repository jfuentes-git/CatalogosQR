using System.Data;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class SubscriptionService(CatalogosQrDbContext db, ITenantContext tenantContext) : ISubscriptionService
{
    public async Task<SubscriptionSummary?> GetCurrentAsync(CancellationToken ct)
    {
        RequireTenant();
        var item = await db.Subscriptions.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        return item is null ? null : ToSummary(item);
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
        if (!Enum.TryParse<SubscriptionStatus>(request.Status, true, out var next) || next is not (SubscriptionStatus.Suspended or SubscriptionStatus.Canceled or SubscriptionStatus.Expired))
            throw new BusinessRuleException("El superadministrador puede suspender, cancelar o marcar como vencida una suscripción; la activación requiere un pago verificado.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == subscriptionId, ct) ?? throw new KeyNotFoundException("Suscripción no encontrada.");
        if (subscription.Status is SubscriptionStatus.Canceled or SubscriptionStatus.Expired)
            throw new BusinessRuleException("La suscripción ya está cerrada.");
        var previous = subscription.Status;
        var now = DateTime.UtcNow;
        subscription.Status = next;
        if (next is SubscriptionStatus.Canceled or SubscriptionStatus.Expired) subscription.EndedAtUtc = now;
        subscription.UpdatedAtUtc = now;
        db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 4, FromStatus = previous, ToStatus = next, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = request.Reason?.Trim() ?? "Cambio manual por superadministrador." });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return ToSummary(subscription);
    }

    private void RequireTenant()
    {
        if (tenantContext.TenantId is null) throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
    }

    private void RequireAdmin()
    {
        if (!tenantContext.IsPlatformAdmin) throw new UnauthorizedAccessException();
    }

    private static SubscriptionSummary ToSummary(Subscription x) => new(x.Id, x.PlanCode, x.PlanVersion, x.Status.ToString(), x.StartedAtUtc, x.CurrentPeriodStartUtc, x.CurrentPeriodEndUtc);
}
