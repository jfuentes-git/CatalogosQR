namespace CatalogosQR.Infrastructure.Tenancy;

public interface ITenantContext
{
    Guid? TenantId { get; }
    bool BypassRls { get; }
    bool IsPlatformAdmin { get; }
    bool IsTenantOwner { get; }
    bool CanManageCatalogDesign { get; }
    Guid? UserId { get; }
    Guid? RoleId { get; }
    string? RoleCode { get; }
    string? RoleName { get; }
    IReadOnlySet<string> AllowedModuleCodes { get; }
    bool HasModuleAccess(string moduleCode);
}

public sealed class TenantContext : ITenantContext
{
    private static readonly IReadOnlySet<string> EmptyModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public Guid? TenantId { get; internal set; }
    public bool BypassRls { get; internal set; }
    public bool IsPlatformAdmin { get; internal set; }
    public bool IsTenantOwner { get; internal set; }
    public bool CanManageCatalogDesign { get; internal set; }
    public Guid? UserId { get; internal set; }
    public Guid? RoleId { get; internal set; }
    public string? RoleCode { get; internal set; }
    public string? RoleName { get; internal set; }
    public IReadOnlySet<string> AllowedModuleCodes { get; internal set; } = EmptyModules;

    public bool HasModuleAccess(string moduleCode) =>
        IsPlatformAdmin || IsTenantOwner || AllowedModuleCodes.Contains(moduleCode);
}
