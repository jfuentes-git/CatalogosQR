using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Customers;

public sealed record CustomerSummary(
    Guid Id,
    string Name,
    string? Phone,
    string? Email,
    string? DeliveryAddress,
    bool IsActive,
    bool IsGeneralPublic,
    DateTime CreatedAtUtc,
    DateTime? LastOrderAtUtc,
    int OrdersCount,
    decimal TotalSpent,
    int TenureDays);

public sealed record CustomersOverviewResponse(
    int CustomerLimit,
    int ActiveCustomersCount,
    int RemainingQuota,
    bool IsUnlimited,
    IReadOnlyList<CustomerSummary> Items);

public sealed record SaveCustomerRequest(
    [Required, MaxLength(160)] string Name,
    [Required, MaxLength(40)] string Phone,
    [EmailAddress, MaxLength(254)] string? Email,
    [MaxLength(500)] string? DeliveryAddress);

public sealed record SetCustomerStatusRequest(bool IsActive);

public interface ICustomerService
{
    Task<CustomersOverviewResponse> GetOverviewAsync(string? search, string? status, CancellationToken ct);
    Task<CustomerSummary> CreateAsync(SaveCustomerRequest request, CancellationToken ct);
    Task<CustomerSummary> UpdateAsync(Guid customerId, SaveCustomerRequest request, CancellationToken ct);
    Task<CustomerSummary> SetStatusAsync(Guid customerId, bool isActive, CancellationToken ct);
    Task<Guid?> EnsureCustomerForPaidOrderAsync(Guid tenantId, string customerName, string customerPhone, string? deliveryAddress, DateTime paidAtUtc, CancellationToken ct);
}
