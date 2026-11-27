using System.Data;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Payments;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CatalogosQR.Infrastructure.Payments;

public sealed class MercadoPagoPaymentService(
    CatalogosQrDbContext db,
    ITenantContext tenantContext,
    IHttpClientFactory clients,
    IConfiguration configuration,
    IExchangeRateService exchangeRates) : IMercadoPagoPaymentService
{
    public async Task<CheckoutPaymentResult> CreateAsync(CreateMercadoPagoRequest request, CancellationToken ct)
    {
        if (request.Method is not (PaymentMethod.MercadoPagoCard or PaymentMethod.MercadoPagoOxxo))
            throw new BusinessRuleException("El método de pago no pertenece a Mercado Pago.");

        var tenantId = tenantContext.TenantId ??
            throw new UnauthorizedAccessException("No hay un negocio activo.");

        var code = request.PlanCode.Trim().ToUpperInvariant();
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(x => x.Code == code && x.IsPublished && !x.IsFree, ct)
            ?? throw new BusinessRuleException("El plan seleccionado no está disponible.");

        var rate = await exchangeRates.GetUsdMxnAsync(ct);
        var amountMxn = decimal.Round(plan.Price * rate.Rate, 2, MidpointRounding.AwayFromZero);
        if (request.Amount > 0 && Math.Abs(request.Amount - amountMxn) > 0.01m)
            throw new BusinessRuleException($"El importe a pagar debe ser ${amountMxn:N2} MXN según la cotización vigente.");

        var availableCodes = await (from pm in db.PlanModules.AsNoTracking()
                                    join module in db.PlatformModules.AsNoTracking() on pm.PlatformModuleId equals module.Id
                                    where pm.SubscriptionPlanId == plan.Id && pm.IsAvailable
                                    select module.Code).ToListAsync(ct);
        var selectedCodes = (request.Modules ?? []).Select(x => x.Trim().ToUpperInvariant()).Distinct().Order().ToArray();
        if (selectedCodes.Any(x => !availableCodes.Contains(x, StringComparer.Ordinal)))
            throw new BusinessRuleException("El plan no incluye uno o más módulos seleccionados.");

        var now = DateTime.UtcNow;
        var subscription = await db.Subscriptions.Where(x => x.Status == SubscriptionStatus.Active && x.PlanCode != "FREE")
            .OrderByDescending(x => x.CurrentPeriodEndUtc).FirstOrDefaultAsync(ct);
        if (subscription?.PendingPlanId is not null)
            throw new BusinessRuleException("Ya existe un cambio/renovación de plan aprobado para el siguiente periodo.");
        if (subscription is not null && subscription.PlanCode == plan.Code && subscription.CurrentPeriodEndUtc is { } activeEnd && activeEnd > now)
            throw new BusinessRuleException("Tu negocio ya tiene este plan activo y habilitado. Elige un plan diferente para solicitar un cambio.");

        if (subscription is null)
        {
            subscription = new Subscription
            {
                TenantId = tenantId,
                SubscriptionPlanId = plan.Id,
                PlanCode = plan.Code,
                PlanVersion = plan.Version,
                PriceSnapshot = plan.Price,
                Currency = "USD",
                BillingPeriod = plan.BillingPeriod,
                Status = SubscriptionStatus.PendingActivation,
                Source = 2
            };
            db.Subscriptions.Add(subscription);
            db.SubscriptionHistory.Add(new SubscriptionHistory
            {
                TenantId = tenantId,
                SubscriptionId = subscription.Id,
                EventType = 0,
                ToStatus = SubscriptionStatus.PendingActivation,
                EffectiveAtUtc = now,
                Reason = $"Solicitud del plan {plan.Name} con Mercado Pago; pendiente de confirmación."
            });
        }

        var payment = new Payment
        {
            TenantId = tenantId,
            SubscriptionId = subscription.Id,
            Amount = amountMxn,
            Currency = "MXN",
            AmountUsdSnapshot = plan.Price,
            ExchangeRateSnapshot = rate.Rate,
            ExchangeRateDateSnapshot = rate.RateDate,
            TargetPlanCode = plan.Code,
            SelectedModules = string.Join(',', selectedCodes),
            Method = request.Method,
            Provider = "MercadoPago",
            Status = PaymentStatus.Pending,
            ExternalReference = $"cqr-{Guid.NewGuid():N}",
            SubmittedAtUtc = now
        };
        db.Payments.Add(payment);
        db.PaymentEvents.Add(new PaymentEvent
        {
            TenantId = tenantId,
            PaymentId = payment.Id,
            ToStatus = PaymentStatus.Pending,
            OccurredAtUtc = now,
            Description = $"Pago Mercado Pago creado para el plan {plan.Name}."
        });
        await db.SaveChangesAsync(ct);

        var token = configuration["MercadoPago:AccessToken"];
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Falta configurar MercadoPago:AccessToken.");

        var client = clients.CreateClient("MercadoPago");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var baseUrl = configuration["PublicCatalogBaseUrl"]?.TrimEnd('/') ?? "https://catalogosqr-75a18.web.app";
        var successUrl = string.IsNullOrWhiteSpace(configuration["MercadoPago:SuccessUrl"]) ? $"{baseUrl}/app/subscription?status=success" : configuration["MercadoPago:SuccessUrl"];
        var failureUrl = string.IsNullOrWhiteSpace(configuration["MercadoPago:FailureUrl"]) ? $"{baseUrl}/app/subscription?status=failure" : configuration["MercadoPago:FailureUrl"];
        var pendingUrl = string.IsNullOrWhiteSpace(configuration["MercadoPago:PendingUrl"]) ? $"{baseUrl}/app/subscription?status=pending" : configuration["MercadoPago:PendingUrl"];

        var rawWebhookUrl = configuration["MercadoPago:WebhookUrl"];
        var notificationUrl = string.IsNullOrWhiteSpace(rawWebhookUrl)
            ? null
            : rawWebhookUrl.Contains("source_news=", StringComparison.OrdinalIgnoreCase)
                ? rawWebhookUrl
                : rawWebhookUrl.Contains('?')
                    ? $"{rawWebhookUrl}&source_news=webhooks"
                    : $"{rawWebhookUrl}?source_news=webhooks";

        var concept = string.IsNullOrWhiteSpace(request.Concept) ? $"CatálogosQR - Plan {plan.Name}" : request.Concept.Trim();
        var payload = new
        {
            items = new[] { new { title = concept, quantity = 1, currency_id = "MXN", unit_price = amountMxn } },
            payer = new { email = request.PayerEmail.Trim() },
            external_reference = payment.ExternalReference,
            notification_url = notificationUrl,
            payment_methods = request.Method == PaymentMethod.MercadoPagoOxxo
                ? new
                {
                    excluded_payment_types = new[]
                    {
                        new { id = "credit_card" },
                        new { id = "debit_card" },
                        new { id = "bank_transfer" }
                    },
                    default_payment_method_id = "oxxo"
                }
                : null,
            back_urls = new { success = successUrl, failure = failureUrl, pending = pendingUrl },
            auto_return = "approved"
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/checkout/preferences", content, ct);

        if (!response.IsSuccessStatusCode)
        {
            var providerDetail = await response.Content.ReadAsStringAsync(ct);
            payment.FailureReason = providerDetail.Length > 500 ? providerDetail[..500] : providerDetail;
            await db.SaveChangesAsync(ct);
            var safeDetail = providerDetail.Length > 300 ? providerDetail[..300] : providerDetail;
            throw new BusinessRuleException($"Mercado Pago rechazó el checkout ({(int)response.StatusCode}): {safeDetail}");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;

        payment.ExternalPreferenceId = root.TryGetProperty("id", out var id) ? id.ToString() : null;
        payment.ExternalReference = root.TryGetProperty("external_reference", out var reference) ? reference.GetString() : payment.ExternalReference;
        payment.ExpiresAtUtc = root.TryGetProperty("date_of_expiration", out var expiration)
            && expiration.ValueKind == JsonValueKind.String
            && DateTime.TryParse(expiration.GetString(), out var expires) ? expires.ToUniversalTime() : null;

        await db.SaveChangesAsync(ct);

        return new CheckoutPaymentResult(
            payment.Id,
            payment.Status.ToString(),
            root.TryGetProperty("init_point", out var initPoint) ? initPoint.GetString() : root.TryGetProperty("sandbox_init_point", out var sandbox) ? sandbox.GetString() : null,
            payment.ExternalReference,
            payment.ExpiresAtUtc
        );
    }

    public async Task ProcessWebhookAsync(PaymentWebhookRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            return;

        var token = configuration["MercadoPago:AccessToken"];
        if (string.IsNullOrWhiteSpace(token))
            return;

        var client = clients.CreateClient("MercadoPago");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync($"/v1/payments/{Uri.EscapeDataString(request.Id)}", ct);
        if (!response.IsSuccessStatusCode)
            return;

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;
        var externalReference = root.TryGetProperty("external_reference", out var referenceElement) ? referenceElement.GetString() : null;
        var payment = await db.Payments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Provider == "MercadoPago" && (x.ExternalPaymentId == request.Id || (externalReference != null && x.ExternalReference == externalReference)), ct);

        if (payment is null)
            return;

        var externalIdChanged = !string.Equals(payment.ExternalPaymentId, request.Id, StringComparison.Ordinal);
        var status = root.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;
        var next = status switch
        {
            "approved" => PaymentStatus.Approved,
            "rejected" => PaymentStatus.Rejected,
            "cancelled" => PaymentStatus.Cancelled,
            "refunded" => PaymentStatus.Refunded,
            _ => PaymentStatus.Pending
        };

        if (payment.Status == next && !externalIdChanged)
            return;

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var previous = payment.Status;
        var now = DateTime.UtcNow;
        payment.ExternalPaymentId = request.Id;
        payment.Status = next;
        payment.PaidAtUtc = next == PaymentStatus.Approved ? now : payment.PaidAtUtc;
        payment.FailureReason = next == PaymentStatus.Rejected ? root.TryGetProperty("status_detail", out var detail) ? detail.GetString() : null : null;
        payment.UpdatedAtUtc = now;

        db.PaymentEvents.Add(new PaymentEvent
        {
            TenantId = payment.TenantId,
            PaymentId = payment.Id,
            FromStatus = previous,
            ToStatus = next,
            OccurredAtUtc = now,
            Description = $"Webhook Mercado Pago: {status ?? "pending"} (ID {request.Id})."
        });

        if (previous != PaymentStatus.Approved && next == PaymentStatus.Approved && payment.SubscriptionId.HasValue)
        {
            await ActivateSubscriptionAsync(payment, now, ct);
        }
        else if (next is PaymentStatus.Rejected or PaymentStatus.Cancelled && payment.SubscriptionId.HasValue)
        {
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == payment.SubscriptionId.Value && x.TenantId == payment.TenantId, ct);
            if (subscription?.Status == SubscriptionStatus.PendingActivation)
            {
                subscription.Status = SubscriptionStatus.Canceled;
                subscription.EndedAtUtc = now;
                subscription.UpdatedAtUtc = now;
                db.SubscriptionHistory.Add(new SubscriptionHistory
                {
                    TenantId = subscription.TenantId,
                    SubscriptionId = subscription.Id,
                    EventType = 2,
                    FromStatus = SubscriptionStatus.PendingActivation,
                    ToStatus = SubscriptionStatus.Canceled,
                    EffectiveAtUtc = now,
                    Reason = $"Pago Mercado Pago {status}."
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task ActivateSubscriptionAsync(Payment payment, DateTime now, CancellationToken ct)
    {
        var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == payment.SubscriptionId && x.TenantId == payment.TenantId, ct);
        if (subscription is null) return;

        var targetPlan = await db.SubscriptionPlans.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Code == payment.TargetPlanCode && x.IsPublished && !x.IsFree, ct);
        if (targetPlan is null) return;

        var applyModulesImmediately = false;
        if (subscription.Status is SubscriptionStatus.PendingActivation or SubscriptionStatus.Expired)
        {
            var others = await db.Subscriptions.IgnoreQueryFilters()
                .Where(x => x.TenantId == subscription.TenantId && x.Status == SubscriptionStatus.Active && x.Id != subscription.Id)
                .ToListAsync(ct);
            foreach (var other in others)
            {
                var oldStatus = other.Status;
                other.Status = SubscriptionStatus.Canceled;
                other.EndedAtUtc = now;
                other.UpdatedAtUtc = now;
                db.SubscriptionHistory.Add(new SubscriptionHistory
                {
                    TenantId = other.TenantId,
                    SubscriptionId = other.Id,
                    EventType = 2,
                    FromStatus = oldStatus,
                    ToStatus = SubscriptionStatus.Canceled,
                    EffectiveAtUtc = now,
                    Reason = "Plan reemplazado tras confirmar pago en Mercado Pago."
                });
            }

            var previous = subscription.Status;
            subscription.Status = SubscriptionStatus.Active;
            subscription.StartedAtUtc = now;
            subscription.CurrentPeriodStartUtc = now;
            subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(now, targetPlan.BillingPeriod);
            subscription.EndedAtUtc = null;
            applyModulesImmediately = true;
            db.SubscriptionHistory.Add(new SubscriptionHistory
            {
                TenantId = subscription.TenantId,
                SubscriptionId = subscription.Id,
                EventType = 1,
                FromStatus = previous,
                ToStatus = SubscriptionStatus.Active,
                EffectiveAtUtc = now,
                Reason = $"Pago Mercado Pago aprobado; activación del plan {targetPlan.Name}."
            });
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
                    Reason = $"Upgrade inmediato en Mercado Pago de {previousPlanCode} al plan {targetPlan.Name}. Nuevo periodo de facturación hasta {subscription.CurrentPeriodEndUtc:O}."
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
                    Reason = $"Pago Mercado Pago por cambio a plan menor ({targetPlan.Name}); se aplicará al vencer el periodo vigente el {currentEnd:O}."
                });
            }
        }
        else if (subscription.Status == SubscriptionStatus.Active && subscription.PlanCode != "FREE")
        {
            var periodStart = subscription.CurrentPeriodEndUtc is { } end && end > now ? end : now;
            subscription.CurrentPeriodStartUtc = periodStart;
            subscription.CurrentPeriodEndUtc = BillingPeriodCalculator.GetEnd(periodStart, targetPlan.BillingPeriod);
            applyModulesImmediately = true;
            db.SubscriptionHistory.Add(new SubscriptionHistory
            {
                TenantId = subscription.TenantId,
                SubscriptionId = subscription.Id,
                EventType = 3,
                FromStatus = SubscriptionStatus.Active,
                ToStatus = SubscriptionStatus.Active,
                EffectiveAtUtc = now,
                Reason = $"Pago Mercado Pago aprobado; renovación/cambio al plan {targetPlan.Name}."
            });
        }

        if (applyModulesImmediately)
        {
            subscription.SubscriptionPlanId = targetPlan.Id;
            subscription.PlanCode = targetPlan.Code;
            subscription.PlanVersion = targetPlan.Version;
            subscription.PriceSnapshot = targetPlan.Price;
            subscription.Currency = targetPlan.Currency;
            subscription.BillingPeriod = targetPlan.BillingPeriod;
            subscription.GraceReviewExtendedUntilUtc = null;
            subscription.GraceExtensionUsed = false;
            await ApplySelectedModulesAsync(subscription.TenantId, targetPlan.Id, payment.SelectedModules, now, ct);
        }
        subscription.UpdatedAtUtc = now;
    }

    private async Task ApplySelectedModulesAsync(Guid tenantId, Guid planId, string? selection, DateTime now, CancellationToken ct)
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
            if (row is null)
            {
                row = new TenantModuleSubscription { TenantId = tenantId, PlatformModuleId = module.Id };
                db.TenantModuleSubscriptions.Add(row);
            }
            var active = string.IsNullOrWhiteSpace(selection) || selected.Contains(module.Code);
            row.Status = active ? PlatformModuleStatus.Active : PlatformModuleStatus.Suspended;
            row.StartedAtUtc = active ? now : row.StartedAtUtc;
            row.Reason = "Activación por pago aprobado en Mercado Pago.";
            row.UpdatedAtUtc = now;
        }
    }
}
