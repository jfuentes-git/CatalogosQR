namespace CatalogosQR.Application.Subscriptions;

public sealed record PublicPlanSummary(string Code, string Name, decimal Price, string Currency, int CatalogLimit, int CategoryLimit, int ProductLimit, int UserLimit, IReadOnlyList<string> AvailableModules, int CashRegisterLimit = 0, int CustomerLimit = 10);

public sealed record ExchangeRateSummary(string BaseCurrency, string QuoteCurrency, decimal Rate, DateOnly RateDate, DateTime FetchedAtUtc, string Provider, bool IsStale);

public interface IExchangeRateService
{
    Task<ExchangeRateSummary> GetUsdMxnAsync(CancellationToken ct);
}

public interface IPublicPlanQueryService
{
    Task<IReadOnlyList<PublicPlanSummary>> GetPublishedPlansAsync(CancellationToken ct);
}
