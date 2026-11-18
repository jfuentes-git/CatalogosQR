using System.Data;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Orders;
using CatalogosQR.Domain.Catalog;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Orders;

public sealed class OrderService(CatalogosQrDbContext db, ITenantContext tenant, IEntitlementService entitlements) : IOrderService
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<PublicOrderReceipt> CreatePublicOrderAsync(string catalogSlug, string idempotencyKey, CreatePublicOrderRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 100)
            throw new BusinessRuleException("Falta una clave de solicitud válida para evitar pedidos duplicados.");

        var catalogData = await db.Catalogs.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.Slug == catalogSlug && c.Status == CatalogStatus.Published)
            .Join(db.Businesses.IgnoreQueryFilters().AsNoTracking(), c => new { c.TenantId }, b => new { b.TenantId },
                (c, b) => new { Catalog = c, Business = b })
            .SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Catálogo público no encontrado.");

        if (!await entitlements.HasActiveModuleAsync(catalogData.Catalog.TenantId, "ORDERS", ct))
            throw new BusinessRuleException("Los pedidos no están habilitados para este catálogo.");

        var existing = await db.Orders.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == catalogData.Catalog.TenantId && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null) return ToReceipt(existing, catalogData.Business.WhatsAppNumber);

        var requestedItems = request.Items.GroupBy(x => x.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToArray();
        if (requestedItems.Any(x => x.Quantity <= 0 || x.Quantity > 999999))
            throw new BusinessRuleException("Las cantidades del pedido no son válidas.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var productIds = requestedItems.Select(x => x.ProductId).ToArray();
        var products = await db.Products.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.TenantId == catalogData.Catalog.TenantId && p.CatalogId == catalogData.Catalog.Id &&
                productIds.Contains(p.Id) && p.Status == ProductStatus.Active)
            .ToListAsync(ct);
        if (products.Count != productIds.Length)
            throw new BusinessRuleException("Uno o más productos ya no están disponibles en este catálogo.");
        if (products.Select(x => x.Currency).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1)
            throw new BusinessRuleException("El catálogo contiene monedas distintas y no se puede calcular el total del pedido.");

        var placedAt = DateTime.UtcNow;
        var order = new Order
        {
            TenantId = catalogData.Catalog.TenantId, CatalogId = catalogData.Catalog.Id,
            OrderNumber = $"CQ-{placedAt:yyMMdd}-{Guid.NewGuid():N}"[..18].ToUpperInvariant(),
            Status = OrderStatus.PendingConfirmation, CustomerName = request.CustomerName.Trim(),
            CustomerPhone = NormalizeContact(request.CustomerPhone), FulfillmentType = request.FulfillmentType,
            DeliveryAddress = Clean(request.DeliveryAddress), TableNumber = Clean(request.TableNumber), Notes = Clean(request.Notes),
            Currency = products[0].Currency, PlacedAtUtc = placedAt, IdempotencyKey = idempotencyKey.Trim()
        };
        var productById = products.ToDictionary(x => x.Id);
        var orderItems = requestedItems.Select(x =>
        {
            var product = productById[x.ProductId];
            return new OrderItem
            {
                TenantId = order.TenantId, OrderId = order.Id, ProductId = product.Id,
                ProductNameSnapshot = product.Name, SkuSnapshot = product.Sku, UnitPrice = product.Price,
                Quantity = x.Quantity, LineTotal = product.Price * x.Quantity, CustomerNote = request.Items.First(i => i.ProductId == x.ProductId).CustomerNote?.Trim()
            };
        }).ToArray();
        order.Subtotal = orderItems.Sum(x => x.LineTotal);
        db.Orders.Add(order);
        db.OrderItems.AddRange(orderItems);
        db.OrderStatusHistory.Add(new OrderStatusHistory
        {
            TenantId = order.TenantId, OrderId = order.Id, FromStatus = null, ToStatus = OrderStatus.PendingConfirmation,
            OccurredAtUtc = placedAt, Note = "Pedido recibido en CatálogosQR; pendiente de confirmación del negocio."
        });
        var members = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == order.TenantId && x.Status == 1).Select(x => x.UserId).ToListAsync(ct);
        foreach (var userId in members)
            db.BusinessNotifications.Add(new BusinessNotification
            {
                TenantId = order.TenantId, UserId = userId, OrderId = order.Id,
                Type = "NEW_ORDER", Message = $"Nuevo pedido {order.OrderNumber} pendiente de confirmación."
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToReceipt(order, catalogData.Business.WhatsAppNumber);
    }

    public async Task<IReadOnlyList<OrderSummary>> GetOrdersAsync(OrderStatus? status, CancellationToken ct)
    {
        await EnsureOrdersAsync(ct);
        var query = db.Orders.AsNoTracking().Where(x => x.TenantId == TenantId);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var orders = await query.OrderByDescending(x => x.PlacedAtUtc).ToListAsync(ct);
        return await MapOrdersAsync(orders, ct);
    }

    public async Task<OrderSummary> GetOrderAsync(Guid orderId, CancellationToken ct)
    {
        await EnsureOrdersAsync(ct);
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == orderId, ct)
            ?? throw new KeyNotFoundException("Pedido no encontrado.");
        return (await MapOrdersAsync([order], ct))[0];
    }

    public async Task<IReadOnlyList<OrderStatusHistoryItem>> GetHistoryAsync(Guid orderId, CancellationToken ct)
    {
        await EnsureOrdersAsync(ct);
        if (!await db.Orders.AnyAsync(x => x.Id == orderId, ct)) throw new KeyNotFoundException("Pedido no encontrado.");
        return await db.OrderStatusHistory.AsNoTracking().Where(x => x.OrderId == orderId).OrderBy(x => x.OccurredAtUtc)
            .Select(x => new OrderStatusHistoryItem(x.Id, x.FromStatus.HasValue ? x.FromStatus.Value.ToString() : null,
                x.ToStatus.ToString(), x.OccurredAtUtc, x.ActorUserId, x.Note)).ToListAsync(ct);
    }

    public async Task<OrderSummary> ChangeStatusAsync(Guid orderId, OrderStatus status, string? note, CancellationToken ct)
    {
        await EnsureOrdersAsync(ct);
        if (tenant.UserId is null) throw new UnauthorizedAccessException("Se requiere un usuario de negocio autenticado.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct)
            ?? throw new KeyNotFoundException("Pedido no encontrado.");
        EnsureValidTransition(order.Status, status);
        var previousStatus = order.Status;
        var now = DateTime.UtcNow;
        var stockControlEnabled = await IsStockControlEnabledAsync(ct);
        var hasInventory = stockControlEnabled && await entitlements.HasActiveModuleAsync(TenantId, "INVENTORY", ct);

        if (status == OrderStatus.Accepted && hasInventory)
            await DeductOrderStockAsync(order, ct);
        if (status == OrderStatus.Canceled && order.DeliveredAtUtc is null && order.StockDeductedAtUtc is not null && order.StockReturnedAtUtc is null)
            await ReturnOrderStockAsync(order, ct);

        if (status == OrderStatus.Accepted)
        {
            order.ConfirmedAtUtc = now;
            order.ConfirmedByUserId = tenant.UserId;
        }
        if (status == OrderStatus.Delivered) order.DeliveredAtUtc = now;
        order.Status = status;
        order.StatusNote = Clean(note);
        order.UpdatedAtUtc = now;
        db.OrderStatusHistory.Add(new OrderStatusHistory
        {
            TenantId = TenantId, OrderId = order.Id, FromStatus = previousStatus,
            ToStatus = status, OccurredAtUtc = now, ActorUserId = tenant.UserId, Note = Clean(note)
        });
        if (status == OrderStatus.Canceled && order.DeliveredAtUtc is not null)
            await NotifyManualStockEntryAsync(order, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await MapOrdersAsync([order], ct))[0];
    }

    public async Task<IReadOnlyList<BusinessNotificationSummary>> GetNotificationsAsync(bool unreadOnly, CancellationToken ct)
    {
        await EnsureOrdersAsync(ct);
        var query = db.BusinessNotifications.AsNoTracking().Where(x => x.UserId == tenant.UserId);
        if (unreadOnly) query = query.Where(x => x.ReadAtUtc == null);
        return await query.Join(db.Orders.AsNoTracking(), n => new { n.TenantId, n.OrderId }, o => new { o.TenantId, OrderId = o.Id },
            (n, o) => new BusinessNotificationSummary(n.Id, o.Id, o.OrderNumber, o.CustomerName, o.Status.ToString(), n.CreatedAtUtc, n.ReadAtUtc))
            .OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(ct);
    }

    public async Task MarkNotificationReadAsync(Guid notificationId, CancellationToken ct)
    {
        await EnsureOrdersAsync(ct);
        var notification = await db.BusinessNotifications.SingleOrDefaultAsync(x => x.Id == notificationId && x.UserId == tenant.UserId, ct)
            ?? throw new KeyNotFoundException("Notificación no encontrada.");
        notification.ReadAtUtc ??= DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<BusinessContactSummary> GetBusinessContactAsync(CancellationToken ct)
    {
        EnsureTenantMemberAsync();
        var business = await db.Businesses.AsNoTracking().SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Negocio no encontrado.");
        return new BusinessContactSummary(business.Name, business.WhatsAppNumber);
    }

    public async Task<BusinessContactSummary> UpdateBusinessContactAsync(UpdateBusinessContactRequest request, CancellationToken ct)
    {
        EnsureTenantMemberAsync();
        if (!tenant.CanManageCatalogDesign) throw new UnauthorizedAccessException("Solo el propietario del negocio puede cambiar el WhatsApp de pedidos.");
        var business = await db.Businesses.SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Negocio no encontrado.");
        if (!string.IsNullOrWhiteSpace(request.BusinessName)) business.Name = request.BusinessName.Trim();
        business.WhatsAppNumber = NormalizeWhatsAppNumber(request.WhatsAppNumber);
        await db.SaveChangesAsync(ct);
        return new BusinessContactSummary(business.Name, business.WhatsAppNumber);
    }

    private async Task DeductOrderStockAsync(Order order, CancellationToken ct)
    {
        var items = await db.OrderItems.Where(x => x.OrderId == order.Id).ToListAsync(ct);
        var productIds = items.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).ToArray();
        var inventory = await db.InventoryItems.Where(x => productIds.Contains(x.ProductId) && x.IsActive).ToDictionaryAsync(x => x.ProductId, ct);
        var missing = items.FirstOrDefault(x => !x.ProductId.HasValue || !inventory.ContainsKey(x.ProductId.Value));
        if (missing is not null) throw new BusinessRuleException($"Configura el control de stock para el producto '{missing.ProductNameSnapshot}' antes de aceptar el pedido.");
        foreach (var line in items)
        {
            var item = inventory[line.ProductId!.Value];
            if (item.QuantityOnHand < line.Quantity)
                throw new BusinessRuleException($"Existencia insuficiente para '{line.ProductNameSnapshot}'. Disponible: {item.QuantityOnHand} {item.UnitCode}.");
            item.QuantityOnHand -= line.Quantity;
            item.UpdatedAtUtc = DateTime.UtcNow;
            db.InventoryMovements.Add(new InventoryMovement
            {
                TenantId = TenantId, InventoryItemId = item.Id, MovementType = InventoryMovementType.OrderDeduction,
                QuantityChange = -line.Quantity, OccurredAtUtc = DateTime.UtcNow, ActorUserId = tenant.UserId,
                OrderId = order.Id, IdempotencyKey = $"order:{order.Id:N}:deduct:{line.ProductId:N}", Note = $"Descuento por aceptación del pedido {order.OrderNumber}"
            });
        }
        order.StockDeductedAtUtc = DateTime.UtcNow;
    }

    private async Task ReturnOrderStockAsync(Order order, CancellationToken ct)
    {
        var lines = await db.OrderItems.Where(x => x.OrderId == order.Id && x.ProductId != null).ToListAsync(ct);
        var ids = lines.Select(x => x.ProductId!.Value).ToArray();
        var inventory = await db.InventoryItems.IgnoreQueryFilters().Where(x => x.TenantId == TenantId && ids.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, ct);
        foreach (var line in lines)
        {
            if (!inventory.TryGetValue(line.ProductId!.Value, out var item)) continue;
            item.QuantityOnHand += line.Quantity;
            item.UpdatedAtUtc = DateTime.UtcNow;
            db.InventoryMovements.Add(new InventoryMovement
            {
                TenantId = TenantId, InventoryItemId = item.Id, MovementType = InventoryMovementType.OrderReturn,
                QuantityChange = line.Quantity, OccurredAtUtc = DateTime.UtcNow, ActorUserId = tenant.UserId,
                OrderId = order.Id, IdempotencyKey = $"order:{order.Id:N}:return:{line.ProductId:N}", Note = $"Devolución por cancelación del pedido {order.OrderNumber} antes de entrega"
            });
        }
        order.StockReturnedAtUtc = DateTime.UtcNow;
    }

    private async Task NotifyManualStockEntryAsync(Order order, CancellationToken ct)
    {
        var members = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == TenantId && x.Status == 1).Select(x => x.UserId).ToListAsync(ct);
        foreach (var userId in members)
            db.BusinessNotifications.Add(new BusinessNotification
            {
                TenantId = TenantId, UserId = userId, OrderId = order.Id, Type = "MANUAL_STOCK_ENTRY",
                Message = $"El pedido {order.OrderNumber} se canceló después de entregarse. Ingresa manualmente el producto cuando vuelva a estar disponible."
            });
    }

    private async Task<IReadOnlyList<OrderSummary>> MapOrdersAsync(IReadOnlyList<Order> orders, CancellationToken ct)
    {
        if (orders.Count == 0) return [];
        var ids = orders.Select(x => x.Id).ToArray();
        var lines = await db.OrderItems.AsNoTracking().Where(x => ids.Contains(x.OrderId)).ToListAsync(ct);
        return orders.Select(order => ToSummary(order, lines.Where(x => x.OrderId == order.Id).ToArray())).ToArray();
    }

    private static OrderSummary ToSummary(Order order, IReadOnlyList<OrderItem> items) => new(
        order.Id, order.OrderNumber, order.Status.ToString(), order.CustomerName, order.CustomerPhone, order.FulfillmentType.ToString(),
        order.DeliveryAddress, order.TableNumber, order.Notes, order.Currency, order.Subtotal, order.PlacedAtUtc,
        order.ConfirmedAtUtc, order.DeliveredAtUtc, order.StatusNote,
        items.Select(x => new OrderItemSummary(x.ProductId ?? Guid.Empty, x.ProductNameSnapshot, x.SkuSnapshot, x.Quantity, x.UnitPrice, x.LineTotal, x.CustomerNote)).ToArray());

    private static PublicOrderReceipt ToReceipt(Order order, string? whatsappNumber) =>
        new(order.Id, order.OrderNumber, order.Status.ToString(), order.Subtotal, order.Currency, whatsappNumber, order.PlacedAtUtc);

    private async Task<bool> IsStockControlEnabledAsync(CancellationToken ct) =>
        await db.InventorySettings.AsNoTracking().AnyAsync(x => x.ControlStockEnabled, ct);

    private async Task EnsureOrdersAsync(CancellationToken ct)
    {
        EnsureTenantMemberAsync();
        if (!await entitlements.HasActiveModuleAsync(TenantId, "ORDERS", ct))
            throw new UnauthorizedAccessException("El módulo Premium de Pedidos no está activo.");
    }

    private void EnsureTenantMemberAsync()
    {
        if (tenant.TenantId is null || tenant.UserId is null) throw new UnauthorizedAccessException("Se requiere una membresía activa de negocio.");
    }

    private static void EnsureValidTransition(OrderStatus from, OrderStatus to)
    {
        var valid = from switch
        {
            OrderStatus.PendingConfirmation => to is OrderStatus.Accepted or OrderStatus.Rejected or OrderStatus.Canceled,
            OrderStatus.Accepted => to is OrderStatus.Preparing or OrderStatus.Canceled,
            OrderStatus.Preparing => to is OrderStatus.Ready or OrderStatus.Canceled,
            OrderStatus.Ready => to is OrderStatus.Delivered or OrderStatus.Canceled,
            OrderStatus.Delivered => to == OrderStatus.Canceled,
            _ => false
        };
        if (!valid) throw new BusinessRuleException($"No se permite cambiar el pedido de {from} a {to}.");
    }

    private static string NormalizeContact(string phone) => new(phone.Trim().Where(c => c is >= '0' and <= '9' || c == '+').ToArray());
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeWhatsAppNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = new string(value.Where(c => c is >= '0' and <= '9').ToArray());
        if (normalized.Length is < 8 or > 15) throw new BusinessRuleException("El número WhatsApp debe incluir entre 8 y 15 dígitos en formato internacional.");
        return normalized;
    }
}
