using Microsoft.AspNetCore.Identity;

namespace CatalogosQR.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public bool IsPlatformAdmin { get; set; }
}
