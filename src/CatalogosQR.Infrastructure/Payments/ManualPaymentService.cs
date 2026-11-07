using System.Data;
using CatalogosQR.Application.Payments;
using CatalogosQR.Application.Common;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Payments;

public sealed class ManualPaymentService(CatalogosQrDbContext db, ITenantContext tenantContext) : IManualPaymentService
{
    public async Task<PaymentReceipt> SubmitTransferAsync(SubmitTransferRequest request, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var premium = await db.SubscriptionPlans.SingleOrDefaultAsync(x => x.Code == "PREMIUM" && x.IsPublished, ct)
            ?? throw new BusinessRuleException("No hay un plan Premium publicado.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        var subscription = await db.Subscriptions.SingleOrDefaultAsync(x => x.Status == SubscriptionStatus.Active && x.PlanCode == premium.Code, ct);
        if (subscription is null)
        {
            subscription = new Subscription
            {
                TenantId = tenantId, SubscriptionPlanId = premium.Id, PlanCode = premium.Code, PlanVersion = premium.Version,
                PriceSnapshot = premium.Price, ActivationPriceSnapshot = premium.ActivationPrice, Currency = premium.Currency,
                BillingPeriod = premium.BillingPeriod, Status = SubscriptionStatus.PendingActivation, Source = 1
            };
            db.Subscriptions.Add(subscription);
            db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = tenantId, SubscriptionId = subscription.Id, EventType = 0, ToStatus = SubscriptionStatus.PendingActivation, EffectiveAtUtc = now, Reason = "Solicitud de activación Premium; pendiente de validación de pago." });
        }
        var payment = new Payment { TenantId = tenantId, SubscriptionId = subscription.Id, Amount = request.Amount, Currency = premium.Currency, Method = PaymentMethod.BankTransfer, Status = PaymentStatus.Submitted, SubmittedAtUtc = now, OccurredAtUtc = request.TransferDateUtc };
        db.Payments.Add(payment);
        db.PaymentReferences.Add(new PaymentReference { TenantId = tenantId, PaymentId = payment.Id, ReferenceValue = request.Reference.Trim(), ReferenceDateUtc = request.TransferDateUtc });
        db.PaymentEvents.Add(new PaymentEvent { TenantId = tenantId, PaymentId = payment.Id, ToStatus = PaymentStatus.Submitted, OccurredAtUtc = now, Description = "Transferencia reportada por el cliente." });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new PaymentReceipt(payment.Id, payment.Status.ToString(), subscription.Id, now);
    }

    public async Task<IReadOnlyList<PaymentReviewItem>> GetPendingPaymentsAsync(CancellationToken ct)
    {
        if (!tenantContext.IsPlatformAdmin) throw new UnauthorizedAccessException();
        return await (from p in db.Payments.IgnoreQueryFilters().AsNoTracking()
                      join r in db.PaymentReferences.IgnoreQueryFilters().AsNoTracking() on new { p.TenantId, PaymentId = p.Id } equals new { r.TenantId, r.PaymentId }
                      join b in db.Businesses.IgnoreQueryFilters().AsNoTracking() on p.TenantId equals b.TenantId
                      where p.Status == PaymentStatus.Submitted || p.Status == PaymentStatus.UnderReview
                      orderby p.SubmittedAtUtc
                      select new PaymentReviewItem(p.Id, p.TenantId, b.Name, p.Amount, p.Currency, r.ReferenceValue, r.ReferenceDateUtc, p.Status.ToString(), p.SubmittedAtUtc)).ToListAsync(ct);
    }

    public async Task<PaymentReviewResult> ReviewAsync(Guid paymentId, ReviewPaymentRequest request, Guid actorUserId, CancellationToken ct)
    {
        if (!tenantContext.IsPlatformAdmin) throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var payment = await db.Payments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == paymentId, ct) ?? throw new KeyNotFoundException("Pago no encontrado.");
        if (payment.Status is not (PaymentStatus.Submitted or PaymentStatus.UnderReview)) throw new BusinessRuleException("El pago ya fue revisado.");
        var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == payment.SubscriptionId && x.TenantId == payment.TenantId, ct)
            ?? throw new BusinessRuleException("La suscripción asociada no existe.");
        var from = payment.Status;
        var now = DateTime.UtcNow;
        payment.Status = request.Approve == true ? PaymentStatus.Verified : PaymentStatus.Rejected;
        payment.ValidatedAtUtc = now; payment.ValidatedByUserId = actorUserId; payment.ValidationNote = request.Note?.Trim(); payment.UpdatedAtUtc = now;
        db.PaymentEvents.Add(new PaymentEvent { TenantId = payment.TenantId, PaymentId = payment.Id, FromStatus = from, ToStatus = payment.Status, OccurredAtUtc = now, ActorUserId = actorUserId, Description = request.Note?.Trim() });
        if (payment.Status == PaymentStatus.Verified)
        {
            if (subscription.Status == SubscriptionStatus.PendingActivation)
            {
                var previousActive = await db.Subscriptions.IgnoreQueryFilters()
                    .Where(x => x.TenantId == subscription.TenantId && x.Status == SubscriptionStatus.Active && x.Id != subscription.Id)
                    .ToListAsync(ct);
                foreach (var previous in previousActive)
                {
                    var previousStatus = previous.Status;
                    previous.Status = SubscriptionStatus.Canceled; previous.EndedAtUtc = now; previous.UpdatedAtUtc = now;
                    db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = previous.TenantId, SubscriptionId = previous.Id, EventType = 2, FromStatus = previousStatus, ToStatus = SubscriptionStatus.Canceled, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = "Plan reemplazado al activar Premium." });
                }
                subscription.Status = SubscriptionStatus.Active; subscription.StartedAtUtc = now; subscription.CurrentPeriodStartUtc = now; subscription.UpdatedAtUtc = now;
                subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(now, subscription.BillingPeriod);
                db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 1, FromStatus = SubscriptionStatus.PendingActivation, ToStatus = SubscriptionStatus.Active, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = "Pago manual verificado; activación Premium." });
            }
            else if (subscription.Status == SubscriptionStatus.Active && subscription.PlanCode == "PREMIUM")
            {
                var periodStart = subscription.CurrentPeriodEndUtc is { } end && end > now ? end : now;
                subscription.CurrentPeriodStartUtc = periodStart;
                subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(periodStart, subscription.BillingPeriod);
                subscription.UpdatedAtUtc = now;
                db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 3, FromStatus = SubscriptionStatus.Active, ToStatus = SubscriptionStatus.Active, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = "Pago manual verificado; renovación de periodo." });
            }
            else throw new BusinessRuleException("La suscripción ya no puede activarse ni renovarse.");
        }
        else if (subscription.Status == SubscriptionStatus.PendingActivation)
        {
            subscription.Status = SubscriptionStatus.Canceled; subscription.EndedAtUtc = now; subscription.UpdatedAtUtc = now;
            db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 2, FromStatus = SubscriptionStatus.PendingActivation, ToStatus = SubscriptionStatus.Canceled, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = request.Note?.Trim() ?? "Pago rechazado." });
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new PaymentReviewResult(payment.Id, payment.Status.ToString(), subscription.Id, subscription.Status.ToString(), subscription.CurrentPeriodEndUtc);
    }
}
