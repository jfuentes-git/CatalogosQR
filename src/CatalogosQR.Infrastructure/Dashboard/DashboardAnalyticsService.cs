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
        static bool IsPaidCustomerOrder(Order o) => IsValidOrder(o) && o.PaymentStatus == OrderPaymentStatus.Paid && o.CustomerId.HasValue;

        // Todo el cálculo de ventas e ingresos se basa estrictamente en pedidos cobrados de clientes en la tabla Customers (sin históricos no registrados)
        var currentPaid = currentOrders.Where(IsPaidCustomerOrder).ToList();
        var previousPaid = previousOrders.Where(IsPaidCustomerOrder).ToList();

        var totalRevenue = currentPaid.Sum(x => x.Subtotal);
        var prevRevenue = previousPaid.Sum(x => x.Subtotal);
        var validOrdersCount = currentPaid.Count;
        var prevOrdersCount = previousPaid.Count;
        var completedCount = currentOrders.Count(x => x.Status == OrderStatus.Delivered);
        var undeliveredCount = currentOrders.Count(x => x.Status is OrderStatus.PendingConfirmation or OrderStatus.Accepted or OrderStatus.Preparing or OrderStatus.Ready);
        var canceledOrRejectedCount = currentOrders.Count(x => !IsValidOrder(x));
        var completionRate = currentOrders.Count > 0 ? Math.Round((decimal)completedCount / currentOrders.Count * 100m, 1) : 0m;

        var avgTicket = validOrdersCount > 0 ? Math.Round(totalRevenue / validOrdersCount, 2) : 0m;
        var prevAvgTicket = prevOrdersCount > 0 ? Math.Round(prevRevenue / prevOrdersCount, 2) : 0m;

        var paidRevenue = totalRevenue;
        var currentUnpaidOrders = currentOrders.Where(x => IsValidOrder(x) && x.PaymentStatus == OrderPaymentStatus.Unpaid).ToList();
        var pendingPaymentRevenue = currentUnpaidOrders.Sum(x => x.Subtotal);
        var unpaidOrdersCount = currentUnpaidOrders.Count;
        var unpaidDeliveredCount = await db.Orders.AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && x.Status == OrderStatus.Delivered && x.PaymentStatus == OrderPaymentStatus.Unpaid, ct);

        var activeOrdersNow = await db.Orders.AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && (x.Status == OrderStatus.PendingConfirmation || x.Status == OrderStatus.Accepted || x.Status == OrderStatus.Preparing || x.Status == OrderStatus.Ready), ct);

        // 1. Pedidos NO cobrados (Saldos por cobrar) por estatus — sin mezclar con pedidos cobrados
        var unpaidOrderStatusBreakdown = new[]
        {
            (Status: OrderStatus.PendingConfirmation, Code: "PendingConfirmation", Label: "Pendiente de confirmación"),
            (Status: OrderStatus.Accepted, Code: "Accepted", Label: "Aceptado"),
            (Status: OrderStatus.Preparing, Code: "Preparing", Label: "En preparación"),
            (Status: OrderStatus.Ready, Code: "Ready", Label: "Listo"),
            (Status: OrderStatus.Delivered, Code: "Delivered", Label: "Entregado (sin cobrar)")
        }.Select(st =>
        {
            var matched = currentUnpaidOrders.Where(x => x.Status == st.Status).ToList();
            var rev = matched.Sum(x => x.Subtotal);
            var share = unpaidOrdersCount > 0 ? Math.Round((decimal)matched.Count / unpaidOrdersCount * 100m, 1) : 0m;
            return new BreakdownMetric(st.Code, st.Label, matched.Count, rev, share);
        }).ToArray();

        // 2. Pedidos COBRADOS por estatus — estrictamente PaymentStatus == Paid && CustomerId != null
        var paidStatusDefs = new[]
        {
            (Status: OrderStatus.Delivered, Code: "Delivered", Label: "Entregado y cobrado"),
            (Status: OrderStatus.Ready, Code: "Ready", Label: "Listo (cobro anticipado)"),
            (Status: OrderStatus.Preparing, Code: "Preparing", Label: "En preparación (cobrado)"),
            (Status: OrderStatus.Accepted, Code: "Accepted", Label: "Aceptado (cobrado)"),
            (Status: OrderStatus.PendingConfirmation, Code: "PendingConfirmation", Label: "Pendiente (cobrado)")
        };
        var paidOrderStatusBreakdown = paidStatusDefs
            .Select(st =>
            {
                var matched = currentPaid.Where(x => x.Status == st.Status).ToList();
                var rev = matched.Sum(x => x.Subtotal);
                var share = validOrdersCount > 0 ? Math.Round((decimal)matched.Count / validOrdersCount * 100m, 1) : 0m;
                return new BreakdownMetric(st.Code, st.Label, matched.Count, rev, share);
            })
            .Where(x => x.Code is "Delivered" or "Ready" || x.Count > 0)
            .ToArray();

        // 3. Pedidos Cancelados y Rechazados (monto y cantidad independientes)
        var currentLostOrders = currentOrders.Where(x => !IsValidOrder(x)).ToList();
        var canceledOrRejectedAmount = currentLostOrders.Sum(x => x.Subtotal);
        var canceledOrRejectedBreakdown = new[]
        {
            (Status: OrderStatus.Canceled, Code: "Canceled", Label: "Cancelado"),
            (Status: OrderStatus.Rejected, Code: "Rejected", Label: "Rechazado")
        }.Select(st =>
        {
            var matched = currentLostOrders.Where(x => x.Status == st.Status).ToList();
            var rev = matched.Sum(x => x.Subtotal);
            var share = canceledOrRejectedCount > 0 ? Math.Round((decimal)matched.Count / canceledOrRejectedCount * 100m, 1) : 0m;
            return new BreakdownMetric(st.Code, st.Label, matched.Count, rev, share);
        }).ToArray();

        // Compatibilidad: desglose general por estatus
        var totalPeriodOrders = currentOrders.Count;
        var orderStatusBreakdown = new[]
        {
            (Status: OrderStatus.PendingConfirmation, Code: "PendingConfirmation", Label: "Pendiente de confirmación"),
            (Status: OrderStatus.Accepted, Code: "Accepted", Label: "Aceptado"),
            (Status: OrderStatus.Preparing, Code: "Preparing", Label: "En preparación"),
            (Status: OrderStatus.Ready, Code: "Ready", Label: "Listo"),
            (Status: OrderStatus.Delivered, Code: "Delivered", Label: "Entregado"),
            (Status: OrderStatus.Canceled, Code: "Canceled", Label: "Cancelado"),
            (Status: OrderStatus.Rejected, Code: "Rejected", Label: "Rechazado")
        }.Select(st =>
        {
            var matched = currentOrders.Where(x => x.Status == st.Status).ToList();
            var rev = matched.Sum(x => x.Subtotal);
            var share = totalPeriodOrders > 0 ? Math.Round((decimal)matched.Count / totalPeriodOrders * 100m, 1) : 0m;
            return new BreakdownMetric(st.Code, st.Label, matched.Count, rev, share);
        }).ToArray();

        // Order items for current paid customer orders
        var currentValidIds = currentPaid.Select(x => x.Id).ToArray();
        var currentItems = currentValidIds.Length == 0
            ? new List<OrderItem>()
            : await db.OrderItems.AsNoTracking()
                .Where(x => x.TenantId == tenantId && currentValidIds.Contains(x.OrderId))
                .ToListAsync(ct);

        var totalItemsQty = currentItems.Sum(x => x.Quantity);
        var avgItemsPerOrder = validOrdersCount > 0 ? Math.Round(totalItemsQty / validOrdersCount, 1) : 0m;

        // Top 5 products (solo pedidos cobrados)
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

        // Daily sales series (solo pedidos cobrados)
        var esMx = CultureInfo.GetCultureInfo("es-MX");
        var byLocalDay = currentPaid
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

        // Fulfillment breakdown (solo pedidos cobrados)
        var fulfillmentBreakdown = new[]
        {
            (Type: OrderFulfillmentType.Delivery, Code: "Delivery", Label: "Entrega a domicilio"),
            (Type: OrderFulfillmentType.DineIn, Code: "DineIn", Label: "Consumo en mesa"),
            (Type: OrderFulfillmentType.Pickup, Code: "Pickup", Label: "Recolección")
        }.Select(ch =>
        {
            var matched = currentPaid.Where(x => x.FulfillmentType == ch.Type).ToList();
            var rev = matched.Sum(x => x.Subtotal);
            var share = validOrdersCount > 0 ? Math.Round((decimal)matched.Count / validOrdersCount * 100m, 1) : 0m;
            return new BreakdownMetric(ch.Code, ch.Label, matched.Count, rev, share);
        }).OrderByDescending(x => x.Count).ToArray();

        // Payment method breakdown from Cashier in period (solo pedidos vinculados a tabla Customers)
        var cashPayments = await (from p in db.OrderCashPayments.AsNoTracking()
                                  join o in db.Orders.AsNoTracking() on new { p.TenantId, Id = p.OrderId } equals new { o.TenantId, o.Id }
                                  where p.TenantId == tenantId
                                        && p.PaidAtUtc >= periodStartUtc && p.PaidAtUtc < periodEndUtc
                                        && o.CustomerId.HasValue
                                  select p).ToListAsync(ct);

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

        // Peak hours (local, solo pedidos cobrados)
        var peakHours = currentPaid
            .GroupBy(x => TimeZoneInfo.ConvertTimeFromUtc(x.PlacedAtUtc, tz).Hour)
            .Select(g => new PeakHourMetric(g.Key, $"{g.Key:00}:00", g.Count(), g.Sum(x => x.Subtotal)))
            .OrderBy(x => x.Hour)
            .ToArray();

        // Retención y consumo por cliente basados exclusivamente en cobros efectuados de clientes registrados en Customers
        var nonGeneralCustomerIds = await db.Customers.AsNoTracking()
            .Where(c => c.TenantId == tenantId && !c.IsGeneralPublic)
            .Select(c => c.Id)
            .ToHashSetAsync(ct);

        var currentPaidCustomerOrders = currentPaid
            .Where(x => x.CustomerId.HasValue && nonGeneralCustomerIds.Contains(x.CustomerId.Value))
            .ToList();

        var currentCustomerIds = currentPaidCustomerOrders
            .Select(x => x.CustomerId!.Value)
            .Distinct()
            .ToArray();

        var returningCount = 0;
        if (currentCustomerIds.Length > 0)
        {
            var lifetimeCounts = await db.Orders.AsNoTracking()
                .Where(x => x.TenantId == tenantId
                            && x.PaymentStatus == OrderPaymentStatus.Paid
                            && x.CustomerId.HasValue
                            && currentCustomerIds.Contains(x.CustomerId.Value)
                            && x.Status != OrderStatus.Rejected && x.Status != OrderStatus.Canceled)
                .GroupBy(x => x.CustomerId!.Value)
                .Select(g => new { CustomerId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Count, ct);

            returningCount = currentCustomerIds.Count(id => lifetimeCounts.GetValueOrDefault(id, 0) >= 2);
        }

        var returningPercent = currentCustomerIds.Length > 0
            ? Math.Round((decimal)returningCount / currentCustomerIds.Length * 100m, 1)
            : 0m;
        var newCustomersCount = Math.Max(0, currentCustomerIds.Length - returningCount);
        var paidCustomerRevenue = currentPaidCustomerOrders.Sum(x => x.Subtotal);
        var avgTicketPerCustomer = currentCustomerIds.Length > 0
            ? Math.Round(paidCustomerRevenue / currentCustomerIds.Length, 2)
            : 0m;

        // Top clientes con mayor consumo en el mes actual (solo cobros efectuados de clientes registrados en Customers)
        var monthStartLocal = new DateTime(todayLocal.Year, todayLocal.Month, 1);
        var monthStartUtc = TimeZoneInfo.ConvertTimeToUtc(monthStartLocal, tz);
        var monthOrders = await db.Orders.AsNoTracking()
            .Where(x => x.TenantId == tenantId
                        && x.PaymentStatus == OrderPaymentStatus.Paid
                        && x.CustomerId.HasValue
                        && x.PlacedAtUtc >= monthStartUtc && x.PlacedAtUtc < periodEndUtc
                        && x.Status != OrderStatus.Rejected && x.Status != OrderStatus.Canceled)
            .ToListAsync(ct);

        var customerLookup = await db.Customers.AsNoTracking()
            .Where(c => c.TenantId == tenantId && !c.IsGeneralPublic)
            .ToDictionaryAsync(c => c.Id, ct);

        var topCustomersMonth = monthOrders
            .Where(o => o.CustomerId.HasValue && customerLookup.ContainsKey(o.CustomerId.Value))
            .GroupBy(o => o.CustomerId!.Value)
            .Select(g =>
            {
                var cust = customerLookup[g.Key];
                var spent = g.Sum(x => x.Subtotal);
                var count = g.Count();
                return new TopCustomerMetric(
                    cust.Id,
                    cust.Name,
                    cust.Phone,
                    cust.Email,
                    count,
                    spent,
                    count > 0 ? Math.Round(spent / count, 2) : 0m,
                    g.Max(x => x.PlacedAtUtc));
            })
            .OrderByDescending(x => x.TotalSpent)
            .ThenByDescending(x => x.OrdersCount)
            .Take(8)
            .ToArray();

        // Clientes en riesgo de inactividad (>30 días sin pedir)
        var cutoffAtRiskUtc = DateTime.UtcNow.AddDays(-30);
        var atRiskRaw = await db.Customers.AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.IsActive && !c.IsGeneralPublic && c.LastOrderAtUtc.HasValue && c.LastOrderAtUtc.Value < cutoffAtRiskUtc)
            .OrderBy(c => c.LastOrderAtUtc)
            .Take(6)
            .ToListAsync(ct);

        var atRiskIds = atRiskRaw.Select(c => c.Id).ToArray();
        var atRiskStats = atRiskIds.Length == 0
            ? new Dictionary<Guid, (int Count, decimal Total)>()
            : await db.Orders.AsNoTracking()
                .Where(o => o.TenantId == tenantId
                            && o.PaymentStatus == OrderPaymentStatus.Paid
                            && o.CustomerId.HasValue && atRiskIds.Contains(o.CustomerId.Value)
                            && o.Status != OrderStatus.Rejected && o.Status != OrderStatus.Canceled)
                .GroupBy(o => o.CustomerId!.Value)
                .Select(g => new { CustomerId = g.Key, Count = g.Count(), Total = g.Sum(x => x.Subtotal) })
                .ToDictionaryAsync(x => x.CustomerId, x => (x.Count, x.Total), ct);

        var atRiskCustomers = atRiskRaw.Select(c =>
        {
            atRiskStats.TryGetValue(c.Id, out var st);
            var daysSince = Math.Max(30, (int)(DateTime.UtcNow - c.LastOrderAtUtc!.Value).TotalDays);
            return new AtRiskCustomerItem(c.Id, c.Name, c.Phone, c.Email, daysSince, st.Count, st.Total);
        }).ToArray();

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
            unpaidDeliveredCount, lowStockAlerts.Count, peakHours, topProducts, returningPercent, currentCustomerIds.Length);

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
            currentCustomerIds.Length,
            returningCount,
            returningPercent,
            lowStockAlerts.Count,
            dailySales,
            topProducts,
            fulfillmentBreakdown,
            paymentMethodBreakdown,
            peakHours,
            lowStockAlerts,
            insights,
            newCustomersCount,
            avgTicketPerCustomer,
            topCustomersMonth,
            atRiskCustomers,
            undeliveredCount,
            orderStatusBreakdown,
            unpaidOrdersCount,
            unpaidOrderStatusBreakdown,
            paidOrderStatusBreakdown,
            canceledOrRejectedAmount,
            canceledOrRejectedBreakdown);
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
