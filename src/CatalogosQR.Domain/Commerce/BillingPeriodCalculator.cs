namespace CatalogosQR.Domain.Commerce;

/// <summary>Calculates the configured billing period boundaries. Code 0 means non-expiring.</summary>
public static class BillingPeriodCalculator
{
    public static DateTime? GetEnd(DateTime startUtc, byte periodCode) => periodCode switch
    {
        1 => startUtc.AddMonths(1),
        2 => startUtc.AddYears(1),
        _ => null
    };
}
