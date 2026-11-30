using System.Data;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Infrastructure.Entitlements;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class SubscriptionExpiryHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<SubscriptionEntitlementOptions> options,
    ILogger<SubscriptionExpiryHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Allow the API host to finish starting before its first database pass.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ExpireSubscriptionsAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "No se pudieron actualizar las suscripciones vencidas."); }
            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    private async Task ExpireSubscriptionsAsync(CancellationToken ct)
    {
        var graceDays = options.Value.GracePeriodDays;
        if (graceDays < 0) throw new InvalidOperationException("Subscriptions:GracePeriodDays no puede ser negativo.");
        var now = DateTime.UtcNow;

        await using var scope = scopeFactory.CreateAsyncScope();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<CatalogosQR.Infrastructure.Tenancy.TenantContext>();
        tenantCtx.BypassRls = true;
        var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var candidates = await (from subscription in db.Subscriptions.IgnoreQueryFilters()
                         join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                         where subscription.Status == SubscriptionStatus.Active && !plan.IsFree &&
                               subscription.CurrentPeriodEndUtc.HasValue
                         select subscription).ToListAsync(ct);
        var scheduled = candidates.Where(x => x.PendingPlanId.HasValue && x.PendingStartsAtUtc <= now).ToList();
        foreach (var subscription in scheduled)
        {
            var target = await db.SubscriptionPlans.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == subscription.PendingPlanId, ct);
            if (target is null)
            {
                logger.LogError("El plan programado {PlanId} para la suscripción {SubscriptionId} no existe.", subscription.PendingPlanId, subscription.Id);
                continue;
            }

            var effectiveStart = subscription.PendingStartsAtUtc!.Value;
            subscription.SubscriptionPlanId = target.Id;
            subscription.PlanCode = subscription.PendingPlanCode ?? target.Code;
            subscription.PlanVersion = subscription.PendingPlanVersion ?? target.Version;
            subscription.PriceSnapshot = subscription.PendingPriceSnapshot ?? target.Price;
            subscription.Currency = subscription.PendingCurrency ?? target.Currency;
            subscription.BillingPeriod = subscription.PendingBillingPeriod ?? target.BillingPeriod;
            subscription.CurrentPeriodStartUtc = effectiveStart;
            subscription.CurrentPeriodEndUtc = subscription.PendingEndsAtUtc ?? BillingPeriodCalculator.GetEnd(effectiveStart, target.BillingPeriod);
            subscription.GraceReviewExtendedUntilUtc = null;
            subscription.GraceExtensionUsed = false;
            subscription.PendingPlanId = null;
            subscription.PendingPlanCode = null;
            subscription.PendingPlanVersion = null;
            subscription.PendingPriceSnapshot = null;
            subscription.PendingCurrency = null;
            subscription.PendingBillingPeriod = null;
            var selectedCodes = (subscription.PendingModules ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            subscription.PendingModules = null;
            subscription.PendingStartsAtUtc = null;
            subscription.PendingEndsAtUtc = null;
            subscription.UpdatedAtUtc = now;

            var modules = await (from planModule in db.PlanModules.IgnoreQueryFilters()
                                 join module in db.PlatformModules.IgnoreQueryFilters() on planModule.PlatformModuleId equals module.Id
                                 where planModule.SubscriptionPlanId == target.Id && planModule.IsAvailable
                                 select new { module.Id, module.Code }).ToListAsync(ct);
            foreach (var module in modules)
            {
                var moduleSubscription = await db.TenantModuleSubscriptions.IgnoreQueryFilters()
                    .Where(x => x.TenantId == subscription.TenantId && x.PlatformModuleId == module.Id)
                    .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.CreatedAtUtc)
                    .FirstOrDefaultAsync(ct);
                if (moduleSubscription is null)
                {
                    moduleSubscription = new TenantModuleSubscription { TenantId = subscription.TenantId, PlatformModuleId = module.Id };
                    db.TenantModuleSubscriptions.Add(moduleSubscription);
                }
                var enabled = selectedCodes.Contains(module.Code);
                moduleSubscription.Status = enabled ? PlatformModuleStatus.Active : PlatformModuleStatus.Suspended;
                moduleSubscription.StartedAtUtc = enabled ? effectiveStart : moduleSubscription.StartedAtUtc;
                moduleSubscription.EndsAtUtc = subscription.CurrentPeriodEndUtc;
                moduleSubscription.Reason = "Plan aprobado aplicado al inicio del nuevo periodo.";
                moduleSubscription.UpdatedAtUtc = now;
            }

            db.SubscriptionHistory.Add(new SubscriptionHistory
            {
                TenantId = subscription.TenantId,
                SubscriptionId = subscription.Id,
                EventType = 1,
                FromStatus = SubscriptionStatus.Active,
                ToStatus = SubscriptionStatus.Active,
                EffectiveAtUtc = effectiveStart,
                Reason = $"Cambio de plan programado aplicado: {target.Name}."
            });
        }
        var platformAdminTenantIds = await (from membership in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                                            join user in db.Users.AsNoTracking() on membership.UserId equals user.Id
                                            where membership.Status == 1 && user.IsPlatformAdmin
                                            select membership.TenantId).Distinct().ToHashSetAsync(ct);

        var due = candidates
            .Where(x => !platformAdminTenantIds.Contains(x.TenantId) &&
                        (x.GraceReviewExtendedUntilUtc ?? x.CurrentPeriodEndUtc!.Value.AddDays(graceDays)) <= now)
            .ToList();

        foreach (var subscription in due)
        {
            subscription.Status = SubscriptionStatus.Expired;
            subscription.EndedAtUtc = now;
            subscription.UpdatedAtUtc = now;
            db.SubscriptionHistory.Add(new CatalogosQR.Domain.Commerce.SubscriptionHistory
            {
                TenantId = subscription.TenantId,
                SubscriptionId = subscription.Id,
                EventType = 4,
                FromStatus = SubscriptionStatus.Active,
                ToStatus = SubscriptionStatus.Expired,
                EffectiveAtUtc = now,
                Reason = "Vencimiento automático después del periodo de gracia configurado."
            });
        }

        if (due.Count > 0 || scheduled.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            if (due.Count > 0)
                logger.LogInformation("Se marcaron {Count} suscripciones vencidas después del periodo de gracia.", due.Count);
            if (scheduled.Count > 0)
                logger.LogInformation("Se aplicaron {Count} cambios de plan programados.", scheduled.Count);
        }
    }
}
