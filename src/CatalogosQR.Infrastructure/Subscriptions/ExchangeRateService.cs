using System.Net.Http.Json;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogosQR.Infrastructure.Subscriptions;

public sealed class ExchangeRateService(CatalogosQrDbContext db, HttpClient http, ILogger<ExchangeRateService> logger) : IExchangeRateService
{
    private static readonly SemaphoreSlim RefreshGate = new(1, 1);
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(24);

    public async Task<ExchangeRateSummary> GetUsdMxnAsync(CancellationToken ct)
    {
        var current = await LatestAsync(ct);
        if (current is not null && DateTime.UtcNow - current.FetchedAtUtc < FreshFor)
            return ToSummary(current, false);

        await RefreshGate.WaitAsync(ct);
        try
        {
            current = await LatestAsync(ct);
            if (current is not null && DateTime.UtcNow - current.FetchedAtUtc < FreshFor)
                return ToSummary(current, false);

            try
            {
                using var response = await http.GetAsync("/v2/rate/usd/mxn", ct);
                response.EnsureSuccessStatusCode();
                var dto = await response.Content.ReadFromJsonAsync<FrankfurterRate>(cancellationToken: ct)
                    ?? throw new InvalidOperationException("Frankfurter devolvió una tasa vacía.");
                if (!string.Equals(dto.Base, "USD", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(dto.Quote, "MXN", StringComparison.OrdinalIgnoreCase) || dto.Rate <= 0)
                    throw new InvalidOperationException("La tasa USD/MXN recibida no es válida.");

                var rateDate = DateOnly.Parse(dto.Date);
                var rate = await db.ExchangeRates.SingleOrDefaultAsync(x => x.BaseCurrency == "USD" && x.QuoteCurrency == "MXN" && x.RateDate == rateDate, ct);
                if (rate is null)
                {
                    rate = new ExchangeRate { BaseCurrency = "USD", QuoteCurrency = "MXN", RateDate = rateDate };
                    db.ExchangeRates.Add(rate);
                }
                rate.Rate = dto.Rate; rate.FetchedAtUtc = DateTime.UtcNow; rate.Provider = "Frankfurter";
                try { await db.SaveChangesAsync(ct); }
                catch (DbUpdateException)
                {
                    if (db.Entry(rate).State != EntityState.Detached) db.Entry(rate).State = EntityState.Detached;
                    current = await LatestAsync(ct);
                    if (current is not null) return ToSummary(current, false);
                    throw;
                }
                return ToSummary(rate, false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "No fue posible actualizar el tipo de cambio USD/MXN; se usará la última tasa almacenada si existe.");
                current = await LatestAsync(ct);
                if (current is null) throw new InvalidOperationException("No hay un tipo de cambio USD/MXN disponible para cotizar.", ex);
                return ToSummary(current, true);
            }
        }
        finally { RefreshGate.Release(); }
    }

    private Task<ExchangeRate?> LatestAsync(CancellationToken ct) => db.ExchangeRates.AsNoTracking()
        .Where(x => x.BaseCurrency == "USD" && x.QuoteCurrency == "MXN")
        .OrderByDescending(x => x.RateDate).ThenByDescending(x => x.FetchedAtUtc).FirstOrDefaultAsync(ct);

    private static ExchangeRateSummary ToSummary(ExchangeRate x, bool stale) =>
        new(x.BaseCurrency, x.QuoteCurrency, x.Rate, x.RateDate, x.FetchedAtUtc, x.Provider, stale);

    private sealed record FrankfurterRate(string Date, string Base, string Quote, decimal Rate);
}
