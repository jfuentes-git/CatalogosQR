using System.Globalization;
using CatalogosQR.Application.Dashboard;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Dashboard;

public sealed class DashboardAnalyticsService(
    CatalogosQrDbContext db,
    ITenantContext tenant,
    IEntitlementService entitlements) : IDashboardAnalyticsService
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<DashboardOverviewResponse> GetOverviewAsync(string? range, CancellationToken ct)
    {
        var tenantId = TenantId;
        if (!await entitlements.HasActiveModuleAsync(tenantId, "DASHBOARD", ct))
            throw new UnauthorizedAccessException("El módulo de Dashboard BI no está activo para este negocio.");

        var business = await db.Businesses.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        var businessName = business?.Name ?? "Tu negocio";
        var currency = business?.DefaultCurrency ?? "MXN";
        var tz = ResolveTimeZone(business?.TimeZoneId);

        var normalizedRange = (range ?? "30d").Trim().ToLowerInvariant();
        if (normalizedRange is not ("today" or "7d" or "30d" or "90d"))
            normalizedRange = "30d";

        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var todayLocal = nowLocal.Date;
        var days = normalizedRange switch
        {
            "today" => 1,
            "7d" => 7,
            "90d" => 90,
            _ => 30
        };

        var periodStartLocal = todayLocal.AddDays(-(days - 1));
        var periodEndLocal = todayLocal.AddDays(1);
        var prevStartLocal = periodStartLocal.AddDays(-days);

        var periodStartUtc = TimeZoneInfo.ConvertTimeToUtc(periodStartLocal, tz);
        var periodEndUtc = TimeZoneInfo.ConvertTimeToUtc(periodEndLocal, tz);
        var prevStartUtc = TimeZoneInfo.ConvertTimeToUtc(prevStartLocal, tz);

        var ordersWindow = await db.Orders.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PlacedAtUtc >= prevStartUtc && x.PlacedAtUtc < periodEndUtc)
            .ToListAsync(ct);

        var currentOrders = ordersWindow.Where(x => x.PlacedAtUtc >= periodStartUtc).ToList();
        var previousOrders = ordersWindow.Where(x => x.PlacedAtUtc < periodStartUtc).ToList();

        static bool IsValidOrder(Order o) => o.Status is not (OrderStatus.Rejected or OrderStatus.Canceled);

        var currentValid = currentOrders.Where(IsValidOrder).ToList();
        var previousValid = previousOrders.Where(IsValidOrder).ToList();

        var totalRevenue = currentValid.Sum(x => x.Subtotal);
        var prevRevenue = previousValid.Sum(x => x.Subtotal);
        var validOrdersCount = currentValid.Count;
        var prevOrdersCount = previousValid.Count;
        var completedCount = currentOrders.Count(x => x.Status == OrderStatus.Delivered);
        var canceledOrRejectedCount = currentOrders.Count(x => !IsValidOrder(x));
        var completionRate = currentOrders.Count > 0 ? Math.Round((decimal)completedCount / currentOrders.Count * 100m, 1) : 0m;

        var avgTicket = validOrdersCount > 0 ? Math.Round(totalRevenue / validOrdersCount, 2) : 0m;
        var prevAvgTicket = prevOrdersCount > 0 ? Math.Round(prevRevenue / prevOrdersCount, 2) : 0m;

        var paidRevenue = currentValid.Where(x => x.PaymentStatus == OrderPaymentStatus.Paid).Sum(x => x.Subtotal);
        var pendingPaymentRevenue = Math.Max(0m, totalRevenue - paidRevenue);
        var unpaidDeliveredCount = await db.Orders.AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && x.Status == OrderStatus.Delivered && x.PaymentStatus == OrderPaymentStatus.Unpaid, ct);

        var activeOrdersNow = await db.Orders.AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && (x.Status == OrderStatus.PendingConfirmation || x.Status == OrderStatus.Accepted || x.Status == OrderStatus.Preparing || x.Status == OrderStatus.Ready), ct);

        // Order items for current valid orders
        var currentValidIds = currentValid.Select(x => x.Id).ToArray();
        var currentItems = currentValidIds.Length == 0
            ? new List<OrderItem>()
            : await db.OrderItems.AsNoTracking()
                .Where(x => x.TenantId == tenantId && currentValidIds.Contains(x.OrderId))
                .ToListAsync(ct);

        var totalItemsQty = currentItems.Sum(x => x.Quantity);
        var avgItemsPerOrder = validOrdersCount > 0 ? Math.Round(totalItemsQty / validOrdersCount, 1) : 0m;

        // Top 5 products
        var itemsRevenueTotal = currentItems.Sum(x => x.LineTotal);
        var topProducts = currentItems
            .GroupBy(x => new { ProductId = x.ProductId ?? Guid.Empty, Name = x.ProductNameSnapshot })
            .Select(g =>
            {
                var rev = g.Sum(x => x.LineTotal);
                var share = itemsRevenueTotal > 0 ? Math.Round(rev / itemsRevenueTotal * 100m, 1) : 0m;
                return new TopProductMetric(g.Key.ProductId, g.Key.Name, g.Sum(x => x.Quantity), rev, share);
            })
            .OrderByDescending(x => x.Revenue)
            .ThenByDescending(x => x.QuantitySold)
            .Take(5)
            .ToArray();

        // Daily sales series
        var esMx = CultureInfo.GetCultureInfo("es-MX");
        var byLocalDay = currentValid
            .GroupBy(x => TimeZoneInfo.ConvertTimeFromUtc(x.PlacedAtUtc, tz).Date)
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(x => x.Subtotal), Count: g.Count()));

        var dailySales = new List<DailySalesPoint>(days);
        for (var i = 0; i < days; i++)
        {
            var day = periodStartLocal.AddDays(i);
            var stat = byLocalDay.GetValueOrDefault(day, (Revenue: 0m, Count: 0));
            dailySales.Add(new DailySalesPoint(
                day.ToString("yyyy-MM-dd"),
                days <= 7 ? day.ToString("ddd d", esMx) : day.ToString("d MMM", esMx),
                stat.Revenue,
                stat.Count));
        }

        // Fulfillment breakdown
        var fulfillmentBreakdown = new[]
        {
            (Type: OrderFulfillmentType.Delivery, Code: "Delivery", Label: "Entrega a domicilio"),
            (Type: OrderFulfillmentType.DineIn, Code: "DineIn", Label: "Consumo en mesa"),
            (Type: OrderFulfillmentType.Pickup, Code: "Pickup", Label: "Recolección")
        }.Select(ch =>
        {
            var matched = currentValid.Where(x => x.FulfillmentType == ch.Type).ToList();
            var rev = matched.Sum(x => x.Subtotal);
            var share = validOrdersCount > 0 ? Math.Round((decimal)matched.Count / validOrdersCount * 100m, 1) : 0m;
            return new BreakdownMetric(ch.Code, ch.Label, matched.Count, rev, share);
        }).OrderByDescending(x => x.Count).ToArray();

        // Payment method breakdown from Cashier in period
        var cashPayments = await db.OrderCashPayments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PaidAtUtc >= periodStartUtc && x.PaidAtUtc < periodEndUtc)
            .ToListAsync(ct);

        var totalPaidCashier = cashPayments.Sum(x => x.AmountDue);
        var paymentMethodBreakdown = cashPayments
            .GroupBy(x => x.Method)
            .Select(g =>
            {
                var rev = g.Sum(x => x.AmountDue);
                var share = totalPaidCashier > 0 ? Math.Round(rev / totalPaidCashier * 100m, 1) : 0m;
                return new BreakdownMetric(g.Key.ToString(), PaymentMethodLabel(g.Key), g.Count(), rev, share);
            })
            .OrderByDescending(x => x.Revenue)
            .ToArray();

        // Peak hours (local)
        var peakHours = currentValid
            .GroupBy(x => TimeZoneInfo.ConvertTimeFromUtc(x.PlacedAtUtc, tz).Hour)
            .Select(g => new PeakHourMetric(g.Key, $"{g.Key:00}:00", g.Count(), g.Sum(x => x.Subtotal)))
            .OrderBy(x => x.Hour)
            .ToArray();

        // Customer retention (by normalized phone in current period vs lifetime)
        var currentPhones = currentValid
            .Select(x => NormalizePhone(x.CustomerPhone))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToArray();

        var returningCount = 0;
        if (currentPhones.Length > 0)
        {
            var allOrdersPhones = await db.Orders.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.Status != OrderStatus.Rejected && x.Status != OrderStatus.Canceled)
                .Select(x => x.CustomerPhone)
                .ToListAsync(ct);

            var lifetimeCounts = allOrdersPhones
                .Select(NormalizePhone)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

            returningCount = currentPhones.Count(p => lifetimeCounts.GetValueOrDefault(p, 0) >= 2);
        }

        var returningPercent = currentPhones.Length > 0
            ? Math.Round((decimal)returningCount / currentPhones.Length * 100m, 1)
            : 0m;

        // Low stock alerts
        var lowStockAlerts = await (from item in db.InventoryItems.AsNoTracking()
                                    join prod in db.Products.AsNoTracking() on new { item.TenantId, Id = item.ProductId } equals new { prod.TenantId, prod.Id }
                                    where item.TenantId == tenantId && item.IsActive && prod.Status != Domain.Shared.ProductStatus.Archived
                                          && item.ReorderLevel.HasValue && item.QuantityOnHand <= item.ReorderLevel.Value
                                    orderby item.QuantityOnHand ascending
                                    select new LowStockAlertItem(item.ProductId, prod.Name, item.QuantityOnHand, item.ReorderLevel!.Value, item.UnitCode))
            .Take(6)
            .ToListAsync(ct);

        var revDelta = CalcDelta(totalRevenue, prevRevenue);
        var ordersDelta = CalcDelta(validOrdersCount, prevOrdersCount);
        var avgTicketDelta = CalcDelta(avgTicket, prevAvgTicket);

        // Automated Data Science Insights
        var insights = BuildInsights(
            totalRevenue, revDelta, validOrdersCount, avgTicket, avgTicketDelta,
            unpaidDeliveredCount, lowStockAlerts.Count, peakHours, topProducts, returningPercent, currentPhones.Length);

        return new DashboardOverviewResponse(
            normalizedRange,
            currency,
            businessName,
            periodStartUtc,
            periodEndUtc,
            totalRevenue,
            revDelta,
            paidRevenue,
            pendingPaymentRevenue,
            unpaidDeliveredCount,
            validOrdersCount,
            ordersDelta,
            completedCount,
            canceledOrRejectedCount,
            completionRate,
            avgTicket,
            avgTicketDelta,
            avgItemsPerOrder,
            activeOrdersNow,
            currentPhones.Length,
            returningCount,
            returningPercent,
            lowStockAlerts.Count,
            dailySales,
            topProducts,
            fulfillmentBreakdown,
            paymentMethodBreakdown,
            peakHours,
            lowStockAlerts,
            insights);
    }

    private static List<DashboardInsight> BuildInsights(
        decimal totalRevenue,
        decimal? revDelta,
        int validOrdersCount,
        decimal avgTicket,
        decimal? avgTicketDelta,
        int unpaidDeliveredCount,
        int lowStockCount,
        IReadOnlyList<PeakHourMetric> peakHours,
        IReadOnlyList<TopProductMetric> topProducts,
        decimal returningPercent,
        int uniqueCustomers)
    {
        var list = new List<DashboardInsight>();

        if (unpaidDeliveredCount > 0)
            list.Add(new DashboardInsight("warn", "Pedidos entregados sin cobrar", $"Tienes {unpaidDeliveredCount} pedido(s) ya entregados pendientes de registro en Caja."));

        if (lowStockCount > 0)
            list.Add(new DashboardInsight("warn", "Alerta de inventario bajo mínimo", $"{lowStockCount} producto(s) alcanzaron su nivel mínimo de stock. Revisa Inventario para reabastecer."));

        if (revDelta.HasValue && validOrdersCount > 0)
        {
            if (revDelta.Value >= 10m)
                list.Add(new DashboardInsight("good", "Crecimiento en ingresos", $"Tus ingresos crecieron +{revDelta.Value:0.0}% respecto al periodo anterior."));
            else if (revDelta.Value <= -10m)
                list.Add(new DashboardInsight("warn", "Caída en ventas", $"Tus ingresos disminuyeron {revDelta.Value:0.0}% frente al periodo anterior. Considera promociones en tus productos estrella."));
        }

        var topHour = peakHours.OrderByDescending(x => x.OrdersCount).FirstOrDefault();
        if (topHour is not null && topHour.OrdersCount > 0)
            list.Add(new DashboardInsight("info", $"Hora pico: {topHour.Label} hrs", $"La mayor demanda ocurre alrededor de las {topHour.Label} hrs ({topHour.OrdersCount} pedido(s)). Asegura personal suficiente en cocina y caja."));

        var star = topProducts.FirstOrDefault();
        if (star is not null && star.SharePercent >= 25m)
            list.Add(new DashboardInsight("info", $"Producto estrella: {star.ProductName}", $"Representa el {star.SharePercent:0.0}% de tus ingresos por productos. Mantenlo siempre disponible y destacado."));

        if (uniqueCustomers >= 3 && returningPercent >= 30m)
            list.Add(new DashboardInsight("good", "Buena recurrencia de clientes", $"El {returningPercent:0.0}% de tus clientes en este periodo ya han pedido más de una vez."));

        if (list.Count == 0 && totalRevenue == 0)
            list.Add(new DashboardInsight("info", "Aún no hay pedidos en este periodo", "Comparte tu código QR o amplía el rango de fechas (30 o 90 días) para analizar tendencias."));

        return list.Take(4).ToList();
    }

    private static decimal? CalcDelta(decimal current, decimal previous)
    {
        if (previous <= 0m) return current > 0m ? 100m : null;
        return Math.Round((current - previous) / previous * 100m, 1);
    }

    private static string NormalizePhone(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? string.Empty : new string(raw.Where(char.IsDigit).ToArray());

    private static string PaymentMethodLabel(CashPaymentMethod method) => method switch
    {
        CashPaymentMethod.Cash => "Efectivo",
        CashPaymentMethod.CardTerminal => "Tarjeta (Terminal)",
        CashPaymentMethod.BankTransfer => "Transferencia",
        _ => "Otro"
    };

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        }
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"); } catch { }
        try { return TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)"); } catch { }
        return TimeZoneInfo.Utc;
    }
}
