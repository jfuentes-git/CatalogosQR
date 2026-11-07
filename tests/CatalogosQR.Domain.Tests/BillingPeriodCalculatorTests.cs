using CatalogosQR.Domain.Commerce;

namespace CatalogosQR.Domain.Tests;

public sealed class BillingPeriodCalculatorTests
{
    [Fact]
    public void Monthly_period_ends_one_calendar_month_after_start()
    {
        var start = new DateTime(2026, 11, 6, 15, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 6, 15, 30, 0, DateTimeKind.Utc), BillingPeriodCalculator.GetEnd(start, 1));
    }

    [Fact]
    public void Non_expiring_plan_has_no_period_end()
    {
        Assert.Null(BillingPeriodCalculator.GetEnd(DateTime.UtcNow, 0));
    }
}
