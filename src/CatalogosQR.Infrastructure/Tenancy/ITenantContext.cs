namespace CatalogosQR.Infrastructure.Tenancy;

public interface ITenantContext
{
    Guid? TenantId { get; }
    bool IsPlatformAdmin { get; }
}

public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; internal set; }
    public bool IsPlatformAdmin { get; internal set; }
}
