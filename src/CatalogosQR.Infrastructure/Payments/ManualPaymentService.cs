using System.Data;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Payments;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Payments;

public sealed class ManualPaymentService(CatalogosQrDbContext db, ITenantContext tenantContext, IExchangeRateService exchangeRates) : IManualPaymentService
{
    public async Task<PaymentReceipt> SubmitTransferAsync(SubmitTransferRequest request, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var code = request.PlanCode.Trim().ToUpperInvariant();
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(x => x.Code == code && x.IsPublished && !x.IsFree, ct)
            ?? throw new BusinessRuleException("El plan seleccionado no está disponible.");
        var rate = await exchangeRates.GetUsdMxnAsync(ct);
        var amountMxn = decimal.Round(plan.Price * rate.Rate, 2, MidpointRounding.AwayFromZero);
        if (Math.Abs(request.Amount - amountMxn) > 0.01m)
            throw new BusinessRuleException($"El importe de la transferencia debe ser ${amountMxn:N2} MXN según la cotización vigente.");

        var availableCodes = await (from pm in db.PlanModules.AsNoTracking()
                                    join module in db.PlatformModules.AsNoTracking() on pm.PlatformModuleId equals module.Id
                                    where pm.SubscriptionPlanId == plan.Id && pm.IsAvailable
                                    select module.Code).ToListAsync(ct);
        var selectedCodes = request.Modules.Select(x => x.Trim().ToUpperInvariant()).Distinct().Order().ToArray();
        if (selectedCodes.Any(x => !availableCodes.Contains(x, StringComparer.Ordinal)))
            throw new BusinessRuleException("El plan no incluye uno o más módulos seleccionados.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = DateTime.UtcNow;
        if (await db.Payments.AnyAsync(x => x.TenantId == tenantId && (x.Status == PaymentStatus.Submitted || x.Status == PaymentStatus.UnderReview), ct))
            throw new BusinessRuleException("Ya existe una transferencia pendiente de revisión para este negocio.");
        var subscription = await db.Subscriptions.Where(x => x.Status == SubscriptionStatus.Active && x.PlanCode != "FREE")
            .OrderByDescending(x => x.CurrentPeriodEndUtc).FirstOrDefaultAsync(ct);
        if (subscription?.PendingPlanId is not null)
            throw new BusinessRuleException("Ya existe un cambio/renovación de plan aprobado para el siguiente periodo.");
        if (subscription is not null && subscription.PlanCode == plan.Code && subscription.CurrentPeriodEndUtc is { } activeEnd && activeEnd > now)
            throw new BusinessRuleException("Tu negocio ya tiene este plan activo y habilitado. Elige un plan diferente para solicitar un cambio.");
        var createdPending = subscription is null;
        if (subscription is null)
        {
            subscription = new Subscription
            {
                TenantId = tenantId, SubscriptionPlanId = plan.Id, PlanCode = plan.Code, PlanVersion = plan.Version,
                PriceSnapshot = plan.Price, Currency = "USD", BillingPeriod = plan.BillingPeriod,
                Status = SubscriptionStatus.PendingActivation, Source = 1
            };
            db.Subscriptions.Add(subscription);
            db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = tenantId, SubscriptionId = subscription.Id,
                EventType = 0, ToStatus = SubscriptionStatus.PendingActivation, EffectiveAtUtc = now,
                Reason = $"Solicitud del plan {plan.Name}; pendiente de validación de transferencia." });
        }

        var payment = new Payment
        {
            TenantId = tenantId, SubscriptionId = subscription.Id, Amount = amountMxn, Currency = "MXN",
            AmountUsdSnapshot = plan.Price, ExchangeRateSnapshot = rate.Rate, ExchangeRateDateSnapshot = rate.RateDate,
            TargetPlanCode = plan.Code, SelectedModules = string.Join(',', selectedCodes),
            Method = PaymentMethod.BankTransfer, Status = PaymentStatus.Submitted, SubmittedAtUtc = now,
            OccurredAtUtc = request.TransferDateUtc
        };
        db.Payments.Add(payment);
        db.PaymentReferences.Add(new PaymentReference { TenantId = tenantId, PaymentId = payment.Id, ReferenceValue = request.Reference.Trim(), ReferenceDateUtc = request.TransferDateUtc });
        db.PaymentEvents.Add(new PaymentEvent { TenantId = tenantId, PaymentId = payment.Id, ToStatus = PaymentStatus.Submitted, OccurredAtUtc = now, Description = "Transferencia reportada por el cliente." });

        DateTime? extensionEnd = null;
        if (!createdPending && subscription.CurrentPeriodEndUtc is { } periodEnd && !subscription.GraceExtensionUsed &&
            now >= periodEnd.AddDays(3) && now < periodEnd.AddDays(5))
        {
            subscription.GraceExtensionUsed = true;
            subscription.GraceReviewExtendedUntilUtc = periodEnd.AddDays(8);
            subscription.UpdatedAtUtc = now;
            extensionEnd = subscription.GraceReviewExtendedUntilUtc;
            db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = tenantId, SubscriptionId = subscription.Id,
                EventType = 5, FromStatus = subscription.Status, ToStatus = subscription.Status, EffectiveAtUtc = now,
                Reason = "Extensión única de 3 días concedida por referencia recibida durante los días 4 o 5 de gracia." });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new PaymentReceipt(payment.Id, payment.Status.ToString(), subscription.Id, now, plan.Price, amountMxn, rate.Rate, extensionEnd);
    }

    public async Task<IReadOnlyList<TenantPaymentItem>> GetTenantPaymentHistoryAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

        return await (from p in db.Payments.AsNoTracking()
                      where p.TenantId == tenantId
                      join r in db.PaymentReferences.AsNoTracking() on new { p.TenantId, PaymentId = p.Id } equals new { r.TenantId, r.PaymentId } into refs
                      from r in refs.DefaultIfEmpty()
                      orderby p.SubmittedAtUtc descending
                      select new TenantPaymentItem(
                          p.Id,
                          p.Amount,
                          p.Currency,
                          p.AmountUsdSnapshot,
                          p.ExchangeRateSnapshot,
                          p.ExchangeRateDateSnapshot,
                          p.TargetPlanCode,
                          p.SelectedModules,
                          p.Method.ToString(),
                          p.Provider,
                          p.Status.ToString(),
                          p.SubmittedAtUtc,
                          p.PaidAtUtc,
                          r != null ? r.ReferenceValue : p.ExternalReference,
                          p.ExternalPaymentId,
                          p.FailureReason,
                          p.ValidationNote
                      )).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentReviewItem>> GetPendingPaymentsAsync(CancellationToken ct)
    {
        if (!tenantContext.IsPlatformAdmin) throw new UnauthorizedAccessException();
        return await (from p in db.Payments.IgnoreQueryFilters().AsNoTracking()
                      join r in db.PaymentReferences.IgnoreQueryFilters().AsNoTracking() on new { p.TenantId, PaymentId = p.Id } equals new { r.TenantId, r.PaymentId }
                      join b in db.Businesses.IgnoreQueryFilters().AsNoTracking() on p.TenantId equals b.TenantId
                      where p.Status == PaymentStatus.Submitted || p.Status == PaymentStatus.UnderReview
                      orderby p.SubmittedAtUtc
                      select new PaymentReviewItem(p.Id, p.TenantId, b.Name, p.Amount, p.Currency, r.ReferenceValue,
                          r.ReferenceDateUtc, p.Status.ToString(), p.SubmittedAtUtc, p.TargetPlanCode, p.AmountUsdSnapshot,
                          p.ExchangeRateSnapshot, p.ExchangeRateDateSnapshot, p.SelectedModules)).ToListAsync(ct);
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
            var targetPlan = await db.SubscriptionPlans.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Code == payment.TargetPlanCode && x.IsPublished && !x.IsFree, ct)
                ?? throw new BusinessRuleException("El plan asociado al pago ya no está publicado.");
            var applyModulesImmediately = false;
            if (subscription.Status == SubscriptionStatus.PendingActivation || subscription.Status == SubscriptionStatus.Expired)
            {
                var others = await db.Subscriptions.IgnoreQueryFilters().Where(x => x.TenantId == subscription.TenantId && x.Status == SubscriptionStatus.Active && x.Id != subscription.Id).ToListAsync(ct);
                foreach (var other in others)
                {
                    var oldStatus = other.Status;
                    other.Status = SubscriptionStatus.Canceled; other.EndedAtUtc = now; other.UpdatedAtUtc = now;
                    db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = other.TenantId, SubscriptionId = other.Id, EventType = 2, FromStatus = oldStatus, ToStatus = SubscriptionStatus.Canceled, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = "Plan reemplazado después de validar el pago." });
                }
                var previous = subscription.Status;
                subscription.Status = SubscriptionStatus.Active; subscription.StartedAtUtc = now; subscription.CurrentPeriodStartUtc = now;
                subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(now, targetPlan.BillingPeriod);
                subscription.EndedAtUtc = null;
                applyModulesImmediately = true;
                db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 1, FromStatus = previous, ToStatus = SubscriptionStatus.Active, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = $"Pago verificado; activación del plan {targetPlan.Name}." });
            }
            else if (subscription.Status == SubscriptionStatus.Active && subscription.PlanCode != "FREE" && subscription.CurrentPeriodEndUtc is { } currentEnd && currentEnd > now)
            {
                var currentPrice = subscription.PriceSnapshot > 0 ? subscription.PriceSnapshot : ((await db.SubscriptionPlans.IgnoreQueryFilters().Where(p => p.Id == subscription.SubscriptionPlanId).Select(p => (decimal?)p.Price).FirstOrDefaultAsync(ct)) ?? 0m);
                var isUpgrade = targetPlan.Price > currentPrice;

                if (isUpgrade)
                {
                    var previousPlanCode = subscription.PlanCode;
                    subscription.SubscriptionPlanId = targetPlan.Id;
                    subscription.PlanCode = targetPlan.Code;
                    subscription.PlanVersion = targetPlan.Version;
                    subscription.PriceSnapshot = targetPlan.Price;
                    subscription.Currency = targetPlan.Currency;
                    subscription.BillingPeriod = targetPlan.BillingPeriod;
                    subscription.CurrentPeriodStartUtc = now;
                    subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(now, targetPlan.BillingPeriod);
                    subscription.PendingPlanId = null;
                    subscription.PendingPlanCode = null;
                    subscription.PendingPlanVersion = null;
                    subscription.PendingPriceSnapshot = null;
                    subscription.PendingCurrency = null;
                    subscription.PendingBillingPeriod = null;
                    subscription.PendingModules = null;
                    subscription.PendingStartsAtUtc = null;
                    subscription.PendingEndsAtUtc = null;
                    subscription.GraceReviewExtendedUntilUtc = null;
                    subscription.GraceExtensionUsed = false;
                    applyModulesImmediately = true;
                    db.SubscriptionHistory.Add(new SubscriptionHistory
                    {
                        TenantId = subscription.TenantId,
                        SubscriptionId = subscription.Id,
                        EventType = 4,
                        FromStatus = SubscriptionStatus.Active,
                        ToStatus = SubscriptionStatus.Active,
                        EffectiveAtUtc = now,
                        ActorUserId = actorUserId,
                        Reason = $"Upgrade inmediato del plan {previousPlanCode} al plan {targetPlan.Name}. Nuevo periodo de facturación hasta {subscription.CurrentPeriodEndUtc:O}."
                    });
                }
                else
                {
                    subscription.PendingPlanId = targetPlan.Id;
                    subscription.PendingPlanCode = targetPlan.Code;
                    subscription.PendingPlanVersion = targetPlan.Version;
                    subscription.PendingPriceSnapshot = targetPlan.Price;
                    subscription.PendingCurrency = targetPlan.Currency;
                    subscription.PendingBillingPeriod = targetPlan.BillingPeriod;
                    subscription.PendingModules = payment.SelectedModules;
                    subscription.PendingStartsAtUtc = currentEnd;
                    subscription.PendingEndsAtUtc = BillingPeriodCalculator.GetEnd(currentEnd, targetPlan.BillingPeriod);
                    db.SubscriptionHistory.Add(new SubscriptionHistory
                    {
                        TenantId = subscription.TenantId,
                        SubscriptionId = subscription.Id,
                        EventType = 6,
                        FromStatus = SubscriptionStatus.Active,
                        ToStatus = SubscriptionStatus.Active,
                        EffectiveAtUtc = now,
                        ActorUserId = actorUserId,
                        Reason = $"Pago aprobado por cambio a plan menor ({targetPlan.Name}); se aplicará al vencer el periodo vigente el {currentEnd:O}."
                    });
                }
            }
            else if (subscription.Status == SubscriptionStatus.Active && subscription.PlanCode != "FREE")
            {
                var periodStart = subscription.CurrentPeriodEndUtc is { } end && end > now ? end : now;
                subscription.CurrentPeriodStartUtc = periodStart;
                subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(periodStart, targetPlan.BillingPeriod);
                applyModulesImmediately = true;
                db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 3, FromStatus = SubscriptionStatus.Active, ToStatus = SubscriptionStatus.Active, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = $"Pago verificado; renovación/cambio al plan {targetPlan.Name}." });
            }
            else throw new BusinessRuleException("La suscripción ya no puede activarse ni renovarse.");

            if (applyModulesImmediately)
            {
                subscription.SubscriptionPlanId = targetPlan.Id; subscription.PlanCode = targetPlan.Code; subscription.PlanVersion = targetPlan.Version;
                subscription.PriceSnapshot = targetPlan.Price; subscription.Currency = targetPlan.Currency; subscription.BillingPeriod = targetPlan.BillingPeriod;
                subscription.GraceReviewExtendedUntilUtc = null; subscription.GraceExtensionUsed = false;
                await ApplySelectedModulesAsync(subscription.TenantId, targetPlan.Id, payment.SelectedModules, actorUserId, now, ct);
            }
            subscription.UpdatedAtUtc = now;
        }
        else if (subscription.Status == SubscriptionStatus.PendingActivation)
        {
            subscription.Status = SubscriptionStatus.Canceled; subscription.EndedAtUtc = now; subscription.UpdatedAtUtc = now;
            db.SubscriptionHistory.Add(new SubscriptionHistory { TenantId = subscription.TenantId, SubscriptionId = subscription.Id, EventType = 2, FromStatus = SubscriptionStatus.PendingActivation, ToStatus = SubscriptionStatus.Canceled, EffectiveAtUtc = now, ActorUserId = actorUserId, Reason = request.Note?.Trim() ?? "Pago rechazado." });
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new PaymentReviewResult(payment.Id, payment.Status.ToString(), subscription.Id, subscription.Status.ToString(), subscription.CurrentPeriodEndUtc);
    }

    private async Task ApplySelectedModulesAsync(Guid tenantId, Guid planId, string? selection, Guid actorId, DateTime now, CancellationToken ct)
    {
        var selected = (selection ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var available = await (from pm in db.PlanModules.IgnoreQueryFilters()
                               join module in db.PlatformModules on pm.PlatformModuleId equals module.Id
                               where pm.SubscriptionPlanId == planId && pm.IsAvailable
                               select new { module.Id, module.Code }).ToListAsync(ct);
        foreach (var module in available)
        {
            var row = await db.TenantModuleSubscriptions.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.PlatformModuleId == module.Id)
                .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
            if (row is null) { row = new TenantModuleSubscription { TenantId = tenantId, PlatformModuleId = module.Id }; db.TenantModuleSubscriptions.Add(row); }
            var active = string.IsNullOrWhiteSpace(selection) || selected.Contains(module.Code);
            row.Status = active ? PlatformModuleStatus.Active : PlatformModuleStatus.Suspended;
            row.StartedAtUtc = active ? now : row.StartedAtUtc; row.GrantedByUserId = actorId;
            row.Reason = "Selección de módulos del plan pagado."; row.UpdatedAtUtc = now;
        }
    }
}
