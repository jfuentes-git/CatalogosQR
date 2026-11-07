using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Identity;

public sealed class RegisterRequest
{
    [Required, EmailAddress, MaxLength(254)] public string Email { get; init; } = string.Empty;
    [Required, MinLength(10), MaxLength(100)] public string Password { get; init; } = string.Empty;
    [Required, MaxLength(160)] public string DisplayName { get; init; } = string.Empty;
    [Required, MaxLength(160)] public string BusinessName { get; init; } = string.Empty;
}

public sealed record RegisterResult(Guid UserId, Guid TenantId, string TenantKey, string BusinessSlug, Guid SubscriptionId);

public interface IRegistrationService
{
    Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);
}
