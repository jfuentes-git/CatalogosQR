using System.Data;
using CatalogosQR.Application.Business;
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

public sealed class OrderService(
    CatalogosQrDbContext db,
    ITenantContext tenant,
    IEntitlementService entitlements,
    IBusinessScheduleService businessSchedule) : IOrderService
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

        var operatingStatus = await businessSchedule.GetPublicOperatingStatusAsync(catalogData.Catalog.TenantId, ct);
        if (operatingStatus.IsEnforced && !operatingStatus.IsOpenNow)
            throw new BusinessRuleException(operatingStatus.Message ?? "El negocio se encuentra fuera de horario de atención.");

        var business = catalogData.Business;
        var isFulfillmentAllowed = request.FulfillmentType switch
        {
            OrderFulfillmentType.Delivery => business.AllowDelivery,
            OrderFulfillmentType.Pickup => business.AllowPickup,
            OrderFulfillmentType.DineIn => business.AllowDineIn,
            _ => false
        };
        if (!isFulfillmentAllowed)
            throw new BusinessRuleException("La forma de entrega seleccionada no está habilitada por este negocio.");
        if (request.FulfillmentType == OrderFulfillmentType.Delivery && string.IsNullOrWhiteSpace(request.DeliveryAddress))
            throw new BusinessRuleException("La dirección de entrega es obligatoria cuando la forma de entrega es Entrega a domicilio.");

        decimal deliveryFee = 0m;
        decimal? deliveryDistanceKm = null;
        if (request.FulfillmentType == OrderFulfillmentType.Delivery && business.IncludeDeliveryFeeInOrders)
        {
            if (business.AutoCalculateDeliveryFee)
            {
                if (!business.Latitude.HasValue || !business.Longitude.HasValue)
                    throw new BusinessRuleException("El negocio tiene activo el cálculo automático de envío pero aún no tiene ubicación configurada en el mapa.");
                if (!request.CustomerLatitude.HasValue || !request.CustomerLongitude.HasValue)
                    throw new BusinessRuleException("Para entrega a domicilio debes seleccionar tu ubicación en el mapa para calcular la distancia y la tarifa de envío.");

                var distanceKm = CalculateHaversineKm(
                    (double)business.Latitude.Value,
                    (double)business.Longitude.Value,
                    (double)request.CustomerLatitude.Value,
                    (double)request.CustomerLongitude.Value);
                deliveryDistanceKm = Math.Round((decimal)distanceKm, 2, MidpointRounding.AwayFromZero);
                var baseFee = Math.Max(0m, business.DeliveryBaseFee ?? 0m);
                var perKm = Math.Max(0m, business.DeliveryFeePerKm ?? 0m);
                deliveryFee = Math.Round(baseFee + (deliveryDistanceKm.Value * perKm), 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                deliveryFee = Math.Round(Math.Max(0m, business.DeliveryBaseFee ?? 0m), 2, MidpointRounding.AwayFromZero);
            }
        }

        var existing = await db.Orders.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == catalogData.Catalog.TenantId && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null) return ToReceipt(existing, catalogData.Business.WhatsAppNumber);

        var requestedItems = request.Items.GroupBy(x => x.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToArray();
        if (requestedItems.Any(x => x.Quantity <= 0 || x.Quantity > 999999))
            throw new BusinessRuleException("Las cantidades del pedido no son válidas.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var productIds = requestedItems.Select(x => x.ProductId).ToArray();
        var catalogLinks = await db.CatalogProducts.IgnoreQueryFilters().AsNoTracking()
            .Where(cp => cp.TenantId == catalogData.Catalog.TenantId && cp.CatalogId == catalogData.Catalog.Id && cp.IsVisible && productIds.Contains(cp.ProductId))
            .ToDictionaryAsync(cp => cp.ProductId, ct);
        var products = await db.Products.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.TenantId == catalogData.Catalog.TenantId &&
                (p.CatalogId == catalogData.Catalog.Id || catalogLinks.Keys.Contains(p.Id)) &&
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
            Currency = products[0].Currency, DeliveryFee = deliveryFee, DeliveryDistanceKm = deliveryDistanceKm, PlacedAtUtc = placedAt, IdempotencyKey = idempotencyKey.Trim()
        };
        var productById = products.ToDictionary(x => x.Id);
        var orderItems = requestedItems.Select(x =>
        {
            var product = productById[x.ProductId];
            var effectivePrice = catalogLinks.TryGetValue(x.ProductId, out var link) && link.PriceOverride.HasValue
                ? link.PriceOverride.Value
                : product.Price;
            return new OrderItem
            {
                TenantId = order.TenantId, OrderId = order.Id, ProductId = product.Id,
                ProductNameSnapshot = product.Name, SkuSnapshot = product.Sku, UnitPrice = effectivePrice,
                Quantity = x.Quantity, LineTotal = effectivePrice * x.Quantity, CustomerNote = request.Items.First(i => i.ProductId == x.ProductId).CustomerNote?.Trim()
            };
        }).ToArray();
        order.Subtotal = orderItems.Sum(x => x.LineTotal) + deliveryFee;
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
        if (status == OrderStatus.Rejected && order.PaymentStatus == OrderPaymentStatus.Paid)
            throw new BusinessRuleException("Este pedido ya fue cobrado y no puede rechazarse; utiliza la opción Cancelar si necesitas anularlo.");
        var previousStatus = order.Status;
        var now = DateTime.UtcNow;
        var stockControlEnabled = await IsStockControlEnabledAsync(ct);
        var hasInventory = stockControlEnabled && await entitlements.HasActiveModuleAsync(TenantId, "INVENTORY", ct);

        if (status == OrderStatus.Accepted && hasInventory && order.StockReservedAtUtc is null)
            await ReserveOrderStockAsync(order, ct);
        if (status == OrderStatus.Delivered && order.StockReservedAtUtc is not null && order.StockDeductedAtUtc is null)
            await FulfillReservedStockAsync(order, ct);
        if (status == OrderStatus.Canceled && order.DeliveredAtUtc is null)
        {
            if (order.StockReservedAtUtc is not null && order.StockDeductedAtUtc is null && order.StockReturnedAtUtc is null)
                await ReleaseReservedStockAsync(order, ct);
            else if (order.StockDeductedAtUtc is not null && order.StockReturnedAtUtc is null)
                await ReturnOrderStockAsync(order, ct);
        }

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
        return await BuildBusinessContactSummaryAsync(business, ct);
    }

    public async Task<BusinessContactSummary> UpdateBusinessContactAsync(UpdateBusinessContactRequest request, CancellationToken ct)
    {
        EnsureTenantMemberAsync();
        if (!tenant.CanManageCatalogDesign) throw new UnauthorizedAccessException("Solo el propietario del negocio puede cambiar los datos del negocio.");
        var business = await db.Businesses.SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Negocio no encontrado.");
        if (!string.IsNullOrWhiteSpace(request.BusinessName)) business.Name = request.BusinessName.Trim();
        if (request.Description is not null) business.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.WhatsAppNumber is not null) business.WhatsAppNumber = NormalizeWhatsAppNumber(request.WhatsAppNumber);
        if (request.FacebookUrl is not null) business.FacebookUrl = string.IsNullOrWhiteSpace(request.FacebookUrl) ? null : request.FacebookUrl.Trim();
        if (request.InstagramUrl is not null) business.InstagramUrl = string.IsNullOrWhiteSpace(request.InstagramUrl) ? null : request.InstagramUrl.Trim();
        if (request.TwitterUrl is not null) business.TwitterUrl = string.IsNullOrWhiteSpace(request.TwitterUrl) ? null : request.TwitterUrl.Trim();
        if (request.StreetAddress is not null) business.StreetAddress = string.IsNullOrWhiteSpace(request.StreetAddress) ? null : request.StreetAddress.Trim();
        if (request.Neighborhood is not null) business.Neighborhood = string.IsNullOrWhiteSpace(request.Neighborhood) ? null : request.Neighborhood.Trim();
        if (request.City is not null) business.City = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        if (request.State is not null) business.State = string.IsNullOrWhiteSpace(request.State) ? null : request.State.Trim();
        if (request.PostalCode is not null) business.PostalCode = string.IsNullOrWhiteSpace(request.PostalCode) ? null : request.PostalCode.Trim();
        if (request.AddressReference is not null) business.AddressReference = string.IsNullOrWhiteSpace(request.AddressReference) ? null : request.AddressReference.Trim();
        await db.SaveChangesAsync(ct);
        return await BuildBusinessContactSummaryAsync(business, ct);
    }

    public async Task<BusinessContactSummary> UpdateBusinessDeliveryTariffsAsync(UpdateBusinessDeliveryTariffsRequest request, CancellationToken ct)
    {
        EnsureTenantMemberAsync();
        if (!tenant.CanManageCatalogDesign) throw new UnauthorizedAccessException("Solo el propietario del negocio puede configurar las tarifas de entrega.");
        var business = await db.Businesses.SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Negocio no encontrado.");

        if (request.DeliveryBaseFee is < 0) throw new BusinessRuleException("La tarifa base de entrega no puede ser negativa.");
        if (request.DeliveryFeePerKm is < 0) throw new BusinessRuleException("El costo por kilómetro no puede ser negativo.");
        if (request.Latitude.HasValue != request.Longitude.HasValue)
            throw new BusinessRuleException("Debes proporcionar tanto la latitud como la longitud del negocio.");

        if (request.IncludeDeliveryFeeInOrders && request.AutoCalculateDeliveryFee)
        {
            var effectiveLat = request.Latitude ?? business.Latitude;
            var effectiveLng = request.Longitude ?? business.Longitude;
            if (!effectiveLat.HasValue || !effectiveLng.HasValue)
                throw new BusinessRuleException("Para activar el cálculo automático por distancia debes fijar la ubicación de tu negocio en el mapa.");
        }

        business.IncludeDeliveryFeeInOrders = request.IncludeDeliveryFeeInOrders;
        business.AutoCalculateDeliveryFee = request.IncludeDeliveryFeeInOrders && request.AutoCalculateDeliveryFee;
        business.DeliveryBaseFee = request.DeliveryBaseFee.HasValue ? Math.Round(request.DeliveryBaseFee.Value, 2, MidpointRounding.AwayFromZero) : null;
        business.DeliveryFeePerKm = request.DeliveryFeePerKm.HasValue ? Math.Round(request.DeliveryFeePerKm.Value, 2, MidpointRounding.AwayFromZero) : null;
        if (request.Latitude.HasValue && request.Longitude.HasValue)
        {
            business.Latitude = Math.Round(request.Latitude.Value, 6, MidpointRounding.AwayFromZero);
            business.Longitude = Math.Round(request.Longitude.Value, 6, MidpointRounding.AwayFromZero);
        }

        await db.SaveChangesAsync(ct);
        return await BuildBusinessContactSummaryAsync(business, ct);
    }

    public async Task<BusinessContactSummary> UpdateBusinessFulfillmentMethodsAsync(UpdateBusinessFulfillmentMethodsRequest request, CancellationToken ct)
    {
        EnsureTenantMemberAsync();
        if (!tenant.CanManageCatalogDesign) throw new UnauthorizedAccessException("Solo el propietario del negocio puede configurar los métodos de entrega.");
        if (!request.AllowDelivery && !request.AllowPickup && !request.AllowDineIn)
            throw new BusinessRuleException("Debes mantener habilitado al menos un método de entrega.");

        var business = await db.Businesses.SingleOrDefaultAsync(x => x.TenantId == TenantId, ct)
            ?? throw new KeyNotFoundException("Negocio no encontrado.");

        business.AllowDelivery = request.AllowDelivery;
        business.AllowPickup = request.AllowPickup;
        business.AllowDineIn = request.AllowDineIn;
        await db.SaveChangesAsync(ct);

        return await BuildBusinessContactSummaryAsync(business, ct);
    }

    private async Task<BusinessContactSummary> BuildBusinessContactSummaryAsync(Domain.Tenancy.Business business, CancellationToken ct)
    {
        var design = await db.CatalogDesigns.AsNoTracking().Where(d => d.TenantId == TenantId && d.LogoAssetId != null).FirstOrDefaultAsync(ct)
            ?? await db.CatalogDesigns.AsNoTracking().FirstOrDefaultAsync(d => d.TenantId == TenantId, ct);
        var logoUrl = design?.LogoAssetId != null ? $"/api/catalogs/design-assets/{design.LogoAssetId}" : null;
        return new BusinessContactSummary(
            business.Name,
            business.WhatsAppNumber,
            business.Slug,
            business.Description,
            business.TimeZoneId,
            business.DefaultCurrency,
            business.FacebookUrl,
            business.InstagramUrl,
            business.TwitterUrl,
            logoUrl,
            design?.PrimaryColor,
            business.StreetAddress,
            business.Neighborhood,
            business.City,
            business.State,
            business.PostalCode,
            business.AddressReference,
            business.Latitude,
            business.Longitude,
            business.IncludeDeliveryFeeInOrders,
            business.AutoCalculateDeliveryFee,
            business.DeliveryBaseFee,
            business.DeliveryFeePerKm,
            business.AllowDelivery,
            business.AllowPickup,
            business.AllowDineIn);
    }

    private async Task ReserveOrderStockAsync(Order order, CancellationToken ct)
    {
        var items = await db.OrderItems.Where(x => x.OrderId == order.Id).ToListAsync(ct);
        var productIds = items.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).ToArray();
        var inventory = await db.InventoryItems.Where(x => productIds.Contains(x.ProductId) && x.IsActive).ToDictionaryAsync(x => x.ProductId, ct);
        var missing = items.FirstOrDefault(x => !x.ProductId.HasValue || !inventory.ContainsKey(x.ProductId.Value));
        if (missing is not null) throw new BusinessRuleException($"Configura el control de stock para el producto '{missing.ProductNameSnapshot}' antes de aceptar el pedido.");
        var now = DateTime.UtcNow;
        foreach (var line in items)
        {
            var item = inventory[line.ProductId!.Value];
            var available = item.QuantityOnHand - item.QuantityReserved;
            if (available < line.Quantity)
                throw new BusinessRuleException($"Existencia disponible insuficiente para '{line.ProductNameSnapshot}'. Disponible: {available} {item.UnitCode} (Físico: {item.QuantityOnHand}, Reservado: {item.QuantityReserved}).");
            item.QuantityReserved += line.Quantity;
            item.UpdatedAtUtc = now;
            db.InventoryMovements.Add(new InventoryMovement
            {
                TenantId = TenantId, InventoryItemId = item.Id, MovementType = InventoryMovementType.OrderReserve,
                QuantityChange = line.Quantity, OccurredAtUtc = now, ActorUserId = tenant.UserId,
                OrderId = order.Id, IdempotencyKey = $"order:{order.Id:N}:reserve:{line.ProductId:N}",
                Note = $"Reserva de inventario al aceptar el pedido {order.OrderNumber}"
            });
        }
        order.StockReservedAtUtc = now;
    }

    private async Task FulfillReservedStockAsync(Order order, CancellationToken ct)
    {
        var lines = await db.OrderItems.Where(x => x.OrderId == order.Id && x.ProductId != null).ToListAsync(ct);
        var ids = lines.Select(x => x.ProductId!.Value).ToArray();
        var inventory = await db.InventoryItems.IgnoreQueryFilters().Where(x => x.TenantId == TenantId && ids.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, ct);
        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            if (!inventory.TryGetValue(line.ProductId!.Value, out var item)) continue;
            if (item.QuantityOnHand < line.Quantity)
                throw new BusinessRuleException($"Existencia física insuficiente para entregar '{line.ProductNameSnapshot}'. Físico: {item.QuantityOnHand} {item.UnitCode}.");
            item.QuantityReserved = Math.Max(0m, item.QuantityReserved - line.Quantity);
            item.QuantityOnHand -= line.Quantity;
            item.UpdatedAtUtc = now;
            db.InventoryMovements.Add(new InventoryMovement
            {
                TenantId = TenantId, InventoryItemId = item.Id, MovementType = InventoryMovementType.OrderDeduction,
                QuantityChange = -line.Quantity, OccurredAtUtc = now, ActorUserId = tenant.UserId,
                OrderId = order.Id, IdempotencyKey = $"order:{order.Id:N}:deduct:{line.ProductId:N}",
                Note = $"Salida física definitiva al entregar el pedido {order.OrderNumber}"
            });
        }
        order.StockDeductedAtUtc = now;
    }

    private async Task ReleaseReservedStockAsync(Order order, CancellationToken ct)
    {
        var lines = await db.OrderItems.Where(x => x.OrderId == order.Id && x.ProductId != null).ToListAsync(ct);
        var ids = lines.Select(x => x.ProductId!.Value).ToArray();
        var inventory = await db.InventoryItems.IgnoreQueryFilters().Where(x => x.TenantId == TenantId && ids.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, ct);
        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            if (!inventory.TryGetValue(line.ProductId!.Value, out var item)) continue;
            item.QuantityReserved = Math.Max(0m, item.QuantityReserved - line.Quantity);
            item.UpdatedAtUtc = now;
            db.InventoryMovements.Add(new InventoryMovement
            {
                TenantId = TenantId, InventoryItemId = item.Id, MovementType = InventoryMovementType.OrderRelease,
                QuantityChange = line.Quantity, OccurredAtUtc = now, ActorUserId = tenant.UserId,
                OrderId = order.Id, IdempotencyKey = $"order:{order.Id:N}:release:{line.ProductId:N}",
                Note = $"Liberación de reserva por cancelación del pedido {order.OrderNumber} antes de entrega"
            });
        }
        order.StockReturnedAtUtc = now;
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
        var productIds = lines.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).Distinct().ToArray();
        var imagesByProduct = productIds.Length == 0
            ? new Dictionary<Guid, Guid[]>()
            : (await db.ProductImages.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == TenantId && productIds.Contains(x.ProductId))
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.SortOrder)
                .Select(x => new { x.ProductId, x.Id })
                .ToListAsync(ct))
                .GroupBy(x => x.ProductId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToArray());

        return orders.Select(order => ToSummary(order, lines.Where(x => x.OrderId == order.Id).ToArray(), imagesByProduct)).ToArray();
    }

    private static OrderSummary ToSummary(Order order, IReadOnlyList<OrderItem> items, IReadOnlyDictionary<Guid, Guid[]> imagesByProduct) => new(
        order.Id, order.OrderNumber, order.Status.ToString(), order.CustomerName, order.CustomerPhone, order.FulfillmentType.ToString(),
        order.DeliveryAddress, order.TableNumber, order.Notes, order.Currency, order.Subtotal, order.PlacedAtUtc,
        order.ConfirmedAtUtc, order.DeliveredAtUtc, order.StatusNote,
        items.Select(x =>
        {
            var ids = x.ProductId.HasValue && imagesByProduct.TryGetValue(x.ProductId.Value, out var list) ? list : [];
            return new OrderItemSummary(
                x.ProductId ?? Guid.Empty,
                x.ProductNameSnapshot,
                x.SkuSnapshot,
                x.Quantity,
                x.UnitPrice,
                x.LineTotal,
                x.CustomerNote,
                ids.Length > 0 ? ids[0] : null,
                ids);
        }).ToArray(),
        order.PaymentStatus.ToString(), order.PaidAtUtc, order.DeliveryFee,
        order.StockReservedAtUtc.HasValue && !order.StockDeductedAtUtc.HasValue && !order.StockReturnedAtUtc.HasValue && order.Status != OrderStatus.Delivered && order.Status != OrderStatus.Canceled,
        order.DeliveryDistanceKm);

    private static PublicOrderReceipt ToReceipt(Order order, string? whatsappNumber) =>
        new(order.Id, order.OrderNumber, order.Status.ToString(), order.Subtotal, order.Currency, whatsappNumber, order.PlacedAtUtc, order.DeliveryFee, order.DeliveryDistanceKm);

    private static double CalculateHaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double EarthRadiusKm = 6371.0;
        static double ToRadians(double deg) => deg * Math.PI / 180.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
              + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2))
              * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusKm * c;
    }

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
