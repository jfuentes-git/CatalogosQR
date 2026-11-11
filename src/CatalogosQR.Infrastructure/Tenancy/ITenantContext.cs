namespace CatalogosQR.Infrastructure.Tenancy;

public interface ITenantContext
{
    Guid? TenantId { get; }
    bool IsPlatformAdmin { get; }
    bool CanManageCatalogDesign { get; }
    Guid? UserId { get; }
}

public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; internal set; }
    public bool IsPlatformAdmin { get; internal set; }
    public bool CanManageCatalogDesign { get; internal set; }
    public Guid? UserId { get; internal set; }
}
