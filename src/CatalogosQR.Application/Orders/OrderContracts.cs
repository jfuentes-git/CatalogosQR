using System.ComponentModel.DataAnnotations;
using CatalogosQR.Domain.Commerce;

namespace CatalogosQR.Application.Orders;

public sealed class CreatePublicOrderRequest : IValidatableObject
{
    [Required, MaxLength(160)] public string CustomerName { get; init; } = string.Empty;
    [Required, MaxLength(40)] public string CustomerPhone { get; init; } = string.Empty;
    public OrderFulfillmentType FulfillmentType { get; init; }
    [MaxLength(500)] public string? DeliveryAddress { get; init; }
    [Range(typeof(decimal), "0", "999999999")] public decimal DeliveryFee { get; init; }
    [Range(typeof(decimal), "-90", "90")] public decimal? CustomerLatitude { get; init; }
    [Range(typeof(decimal), "-180", "180")] public decimal? CustomerLongitude { get; init; }
    [MaxLength(40)] public string? TableNumber { get; init; }
    [MaxLength(1000)] public string? Notes { get; init; }
    [Required, MinLength(1), MaxLength(50)] public IReadOnlyList<CreatePublicOrderItemRequest> Items { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(FulfillmentType))
            yield return new ValidationResult("Selecciona una forma de entrega válida.", [nameof(FulfillmentType)]);
        if (FulfillmentType == OrderFulfillmentType.Delivery && string.IsNullOrWhiteSpace(DeliveryAddress))
            yield return new ValidationResult("La dirección es obligatoria para entrega a domicilio.", [nameof(DeliveryAddress)]);
        if (FulfillmentType != OrderFulfillmentType.Delivery && !string.IsNullOrWhiteSpace(DeliveryAddress))
            yield return new ValidationResult("La dirección solo aplica para entrega a domicilio.", [nameof(DeliveryAddress)]);
        if (FulfillmentType != OrderFulfillmentType.Delivery && DeliveryFee > 0)
            yield return new ValidationResult("El costo de envío solo aplica para entrega a domicilio.", [nameof(DeliveryFee)]);
        if (CustomerLatitude.HasValue != CustomerLongitude.HasValue)
            yield return new ValidationResult("Las coordenadas de entrega deben incluir latitud y longitud.", [nameof(CustomerLatitude), nameof(CustomerLongitude)]);
        if (FulfillmentType != OrderFulfillmentType.Delivery && (CustomerLatitude.HasValue || CustomerLongitude.HasValue))
            yield return new ValidationResult("Las coordenadas solo aplican para entrega a domicilio.", [nameof(CustomerLatitude)]);
        if (FulfillmentType == OrderFulfillmentType.DineIn && string.IsNullOrWhiteSpace(TableNumber))
            yield return new ValidationResult("El número de mesa es obligatorio para consumo en el negocio.", [nameof(TableNumber)]);
        if (FulfillmentType != OrderFulfillmentType.DineIn && !string.IsNullOrWhiteSpace(TableNumber))
            yield return new ValidationResult("El número de mesa solo aplica para consumo en el negocio.", [nameof(TableNumber)]);
        if (!CustomerPhone.Any(char.IsDigit) || CustomerPhone.Count(char.IsDigit) < 8)
            yield return new ValidationResult("Captura un número de contacto válido.", [nameof(CustomerPhone)]);
    }
}

public sealed class CreatePublicOrderItemRequest
{
    [Required] public Guid ProductId { get; init; }
    [Range(typeof(decimal), "0.0001", "999999")] public decimal Quantity { get; init; }
    [MaxLength(500)] public string? CustomerNote { get; init; }
}

public sealed record OrderItemSummary(Guid ProductId, string ProductName, string? Sku, decimal Quantity, decimal UnitPrice, decimal LineTotal, string? CustomerNote = null, Guid? PrimaryImageId = null, IReadOnlyList<Guid>? ImageIds = null);
public sealed record OrderSummary(Guid Id, string OrderNumber, string Status, string CustomerName, string CustomerPhone,
    string FulfillmentType, string? DeliveryAddress, string? TableNumber, string? Notes, string Currency,
    decimal Subtotal, DateTime PlacedAtUtc, DateTime? ConfirmedAtUtc, DateTime? DeliveredAtUtc,
    string? StatusNote, IReadOnlyList<OrderItemSummary> Items,
    string PaymentStatus = "Unpaid", DateTime? PaidAtUtc = null, decimal DeliveryFee = 0, bool HasReservedStock = false, decimal? DeliveryDistanceKm = null);
public sealed record PublicOrderReceipt(Guid Id, string OrderNumber, string Status, decimal Subtotal, string Currency,
    string? WhatsAppNumber, DateTime PlacedAtUtc, decimal DeliveryFee = 0, decimal? DeliveryDistanceKm = null);
public sealed record OrderStatusHistoryItem(Guid Id, string? FromStatus, string ToStatus, DateTime OccurredAtUtc, Guid? ActorUserId, string? Note);
public sealed record BusinessNotificationSummary(Guid Id, Guid OrderId, string OrderNumber, string CustomerName, string Status, DateTime CreatedAtUtc, DateTime? ReadAtUtc);
public sealed record BusinessContactSummary(
    string BusinessName,
    string? WhatsAppNumber,
    string? Slug = null,
    string? Description = null,
    string? TimeZoneId = null,
    string? DefaultCurrency = null,
    string? FacebookUrl = null,
    string? InstagramUrl = null,
    string? TwitterUrl = null,
    string? LogoUrl = null,
    string? PrimaryColor = null,
    string? StreetAddress = null,
    string? Neighborhood = null,
    string? City = null,
    string? State = null,
    string? PostalCode = null,
    string? AddressReference = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    bool IncludeDeliveryFeeInOrders = false,
    bool AutoCalculateDeliveryFee = false,
    decimal? DeliveryBaseFee = null,
    decimal? DeliveryFeePerKm = null,
    bool AllowDelivery = true,
    bool AllowPickup = true,
    bool AllowDineIn = true
);
public sealed class UpdateBusinessFulfillmentMethodsRequest
{
    public bool AllowDelivery { get; init; } = true;
    public bool AllowPickup { get; init; } = true;
    public bool AllowDineIn { get; init; } = true;
}
public sealed class UpdateBusinessDeliveryTariffsRequest
{
    public bool IncludeDeliveryFeeInOrders { get; init; }
    public bool AutoCalculateDeliveryFee { get; init; }
    [Range(typeof(decimal), "0", "999999")] public decimal? DeliveryBaseFee { get; init; }
    [Range(typeof(decimal), "0", "999999")] public decimal? DeliveryFeePerKm { get; init; }
    [Range(typeof(decimal), "-90", "90")] public decimal? Latitude { get; init; }
    [Range(typeof(decimal), "-180", "180")] public decimal? Longitude { get; init; }
}
public sealed class UpdateBusinessContactRequest
{
    [MaxLength(160)] public string? BusinessName { get; init; }
    [MaxLength(20)] public string? WhatsAppNumber { get; init; }
    [MaxLength(500)] public string? Description { get; init; }
    [MaxLength(300)] public string? FacebookUrl { get; init; }
    [MaxLength(300)] public string? InstagramUrl { get; init; }
    [MaxLength(300)] public string? TwitterUrl { get; init; }
    [MaxLength(200)] public string? StreetAddress { get; init; }
    [MaxLength(120)] public string? Neighborhood { get; init; }
    [MaxLength(100)] public string? City { get; init; }
    [MaxLength(100)] public string? State { get; init; }
    [MaxLength(20)] public string? PostalCode { get; init; }
    [MaxLength(250)] public string? AddressReference { get; init; }
}
public sealed class ChangeOrderStatusRequest { [MaxLength(500)] public string? Note { get; init; } }

public interface IOrderService
{
    Task<PublicOrderReceipt> CreatePublicOrderAsync(string catalogSlug, string idempotencyKey, CreatePublicOrderRequest request, CancellationToken ct);
    Task<IReadOnlyList<OrderSummary>> GetOrdersAsync(OrderStatus? status, CancellationToken ct);
    Task<OrderSummary> GetOrderAsync(Guid orderId, CancellationToken ct);
    Task<IReadOnlyList<OrderStatusHistoryItem>> GetHistoryAsync(Guid orderId, CancellationToken ct);
    Task<OrderSummary> ChangeStatusAsync(Guid orderId, OrderStatus status, string? note, CancellationToken ct);
    Task<IReadOnlyList<BusinessNotificationSummary>> GetNotificationsAsync(bool unreadOnly, CancellationToken ct);
    Task MarkNotificationReadAsync(Guid notificationId, CancellationToken ct);
    Task<BusinessContactSummary> GetBusinessContactAsync(CancellationToken ct);
    Task<BusinessContactSummary> UpdateBusinessContactAsync(UpdateBusinessContactRequest request, CancellationToken ct);
    Task<BusinessContactSummary> UpdateBusinessDeliveryTariffsAsync(UpdateBusinessDeliveryTariffsRequest request, CancellationToken ct);
    Task<BusinessContactSummary> UpdateBusinessFulfillmentMethodsAsync(UpdateBusinessFulfillmentMethodsRequest request, CancellationToken ct);
}

public sealed record AdminModuleSubscriptionSummary(Guid TenantId, string BusinessName, string ModuleCode, string ModuleName,
    string Status, DateTime? EndsAtUtc, string? Reason, bool HasActivePremium, string? CurrentPlanCode,
    string? CurrentPlanStatus, DateTime? CurrentPlanEndsAtUtc);
public sealed record TenantModuleSummary(string ModuleCode, string ModuleName, string Status, bool IsAvailable, DateTime? EndsAtUtc, bool IsIncludedInPlan = false);
public sealed class SaveTenantModulesRequest
{
    [Required] public IReadOnlyList<string> EnabledModuleCodes { get; init; } = [];
}
public sealed class SetModuleSubscriptionRequest
{
    public bool Active { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    [MaxLength(300)] public string? Reason { get; init; }
}

public interface IPlatformModuleService
{
    Task<IReadOnlyList<TenantModuleSummary>> GetCurrentTenantSubscriptionsAsync(CancellationToken ct);
    Task<IReadOnlyList<TenantModuleSummary>> SaveCurrentTenantModulesAsync(SaveTenantModulesRequest request, Guid actorUserId, CancellationToken ct);
    Task<IReadOnlyList<AdminModuleSubscriptionSummary>> GetSubscriptionsAsync(Guid? tenantId, CancellationToken ct);
    Task<AdminModuleSubscriptionSummary> SetSubscriptionAsync(Guid tenantId, string moduleCode, SetModuleSubscriptionRequest request, Guid actorUserId, CancellationToken ct);
}
