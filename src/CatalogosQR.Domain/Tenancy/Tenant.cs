using CatalogosQR.Domain.Shared;

namespace CatalogosQR.Domain.Tenancy;

public sealed class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = Guid.NewGuid().ToString("N");
    public TenantStatus Status { get; set; } = TenantStatus.Active;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DeactivatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public Business Business { get; set; } = null!;
}

public sealed class Business : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? WhatsAppNumber { get; set; }
    public string? FacebookUrl { get; set; }
    public string? InstagramUrl { get; set; }
    public string? TwitterUrl { get; set; }
    public string? StreetAddress { get; set; }
    public string? Neighborhood { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? AddressReference { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IncludeDeliveryFeeInOrders { get; set; }
    public bool AutoCalculateDeliveryFee { get; set; }
    public decimal? DeliveryBaseFee { get; set; }
    public decimal? DeliveryFeePerKm { get; set; }
    public bool AllowDelivery { get; set; } = true;
    public bool AllowPickup { get; set; } = true;
    public bool AllowDineIn { get; set; } = true;
    public string TimeZoneId { get; set; } = "America/Mexico_City";
    public string DefaultCurrency { get; set; } = "MXN";
    public bool EnforceOperatingHours { get; set; }
    public byte Status { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BusinessOperatingHour : TenantEntity
{
    public Guid BusinessId { get; set; }
    /// <summary>0 = Sunday, 1 = Monday, ..., 6 = Saturday</summary>
    public byte DayOfWeek { get; set; }
    public bool IsOpen { get; set; } = true;
    public TimeOnly OpenTime { get; set; } = new(9, 0);
    public TimeOnly CloseTime { get; set; } = new(21, 0);
}

public sealed class BusinessScheduleOverride : TenantEntity
{
    public Guid BusinessId { get; set; }
    public DateOnly Date { get; set; }
    public bool IsOpen { get; set; }
    public TimeOnly? OpenTime { get; set; }
    public TimeOnly? CloseTime { get; set; }
    public string? Note { get; set; }
}

public sealed class TenantUser
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public byte Status { get; set; }
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class TenantInvitation : TenantEntity, ITenantOwned
{
    public string Email { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public Guid RoleId { get; set; }
    public Guid InvitedByUserId { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? AcceptedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public DateTime? RejectedAtUtc { get; set; }
}

public sealed class Role
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public byte Scope { get; set; }
    public bool IsSystem { get; set; }
}

public sealed class Permission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }
}

