namespace CatalogosQR.Application.Dashboard;

public sealed record DailySalesPoint(string Date, string Label, decimal Revenue, int OrdersCount);

public sealed record TopProductMetric(Guid ProductId, string ProductName, decimal QuantitySold, decimal Revenue, decimal SharePercent);

public sealed record BreakdownMetric(string Code, string Label, int Count, decimal Revenue, decimal SharePercent);

public sealed record PeakHourMetric(int Hour, string Label, int OrdersCount, decimal Revenue);

public sealed record LowStockAlertItem(Guid ProductId, string ProductName, decimal QuantityOnHand, decimal ReorderLevel, string UnitCode);

public sealed record DashboardInsight(string Severity, string Title, string Description);

public sealed record TopCustomerMetric(
    Guid? CustomerId,
    string CustomerName,
    string? Phone,
    string? Email,
    int OrdersCount,
    decimal TotalSpent,
    decimal AverageTicket,
    DateTime? LastOrderAtUtc);

public sealed record AtRiskCustomerItem(
    Guid CustomerId,
    string CustomerName,
    string? Phone,
    string? Email,
    int DaysSinceLastOrder,
    int TotalOrders,
    decimal LifetimeSpent);

public sealed record DashboardOverviewResponse(
    string Range,
    string Currency,
    string BusinessName,
    DateTime PeriodStartUtc,
    DateTime PeriodEndUtc,
    decimal TotalRevenue,
    decimal? RevenueDeltaPercent,
    decimal PaidRevenue,
    decimal PendingPaymentRevenue,
    int UnpaidDeliveredCount,
    int ValidOrdersCount,
    decimal? OrdersDeltaPercent,
    int CompletedOrdersCount,
    int CanceledOrRejectedCount,
    decimal CompletionRatePercent,
    decimal AverageTicket,
    decimal? AverageTicketDeltaPercent,
    decimal AvgItemsPerOrder,
    int ActiveOrdersNowCount,
    int UniqueCustomersCount,
    int ReturningCustomersCount,
    decimal ReturningCustomersPercent,
    int LowStockCount,
    IReadOnlyList<DailySalesPoint> DailySales,
    IReadOnlyList<TopProductMetric> TopProducts,
    IReadOnlyList<BreakdownMetric> FulfillmentBreakdown,
    IReadOnlyList<BreakdownMetric> PaymentMethodBreakdown,
    IReadOnlyList<PeakHourMetric> PeakHours,
    IReadOnlyList<LowStockAlertItem> LowStockAlerts,
    IReadOnlyList<DashboardInsight> Insights,
    int NewCustomersCount = 0,
    decimal AverageTicketPerCustomer = 0m,
    IReadOnlyList<TopCustomerMetric>? TopCustomersMonth = null,
    IReadOnlyList<AtRiskCustomerItem>? AtRiskCustomers = null,
    int UndeliveredOrdersCount = 0,
    IReadOnlyList<BreakdownMetric>? OrderStatusBreakdown = null,
    int UnpaidOrdersCount = 0,
    IReadOnlyList<BreakdownMetric>? UnpaidOrderStatusBreakdown = null,
    IReadOnlyList<BreakdownMetric>? PaidOrderStatusBreakdown = null,
    decimal CanceledOrRejectedAmount = 0m,
    IReadOnlyList<BreakdownMetric>? CanceledOrRejectedBreakdown = null);

public interface IDashboardAnalyticsService
{
    Task<DashboardOverviewResponse> GetOverviewAsync(string? range, CancellationToken ct);
}
