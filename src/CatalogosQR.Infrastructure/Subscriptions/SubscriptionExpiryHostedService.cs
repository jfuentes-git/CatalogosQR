using System.Data;
using CatalogosQR.Domain.Shared;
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
        var cutoff = now.AddDays(-graceDays);

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var due = await (from subscription in db.Subscriptions.IgnoreQueryFilters()
                         join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                         where subscription.Status == SubscriptionStatus.Active && !plan.IsFree &&
                               subscription.CurrentPeriodEndUtc.HasValue && subscription.CurrentPeriodEndUtc.Value <= cutoff
                         select subscription).ToListAsync(ct);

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

        if (due.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            logger.LogInformation("Se marcaron {Count} suscripciones vencidas después del periodo de gracia.", due.Count);
        }
    }
}
