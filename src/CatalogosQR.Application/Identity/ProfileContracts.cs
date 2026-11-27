using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Identity;

public sealed record UserProfileSummary(
    Guid UserId,
    string Email,
    string DisplayName,
    string? PhoneNumber,
    string? JobTitle,
    Guid? TenantId,
    string? BusinessName,
    Guid? RoleId,
    string? RoleCode,
    string? RoleName,
    bool IsOwner,
    bool IsPlatformAdmin,
    bool IsDeactivated,
    string? DeactivatedBusinessName,
    IReadOnlyList<string> AllowedModuleCodes);

public sealed class UpdateUserProfileRequest
{
    [Required, MaxLength(160)] public string DisplayName { get; init; } = string.Empty;
    [MaxLength(30)] public string? PhoneNumber { get; init; }
    [MaxLength(80)] public string? JobTitle { get; init; }
}

public sealed class ChangePasswordRequest
{
    [Required] public string CurrentPassword { get; init; } = string.Empty;
    [Required, MinLength(10)] public string NewPassword { get; init; } = string.Empty;
}

public interface IUserProfileService
{
    Task<UserProfileSummary> GetCurrentAsync(CancellationToken ct);
    Task<UserProfileSummary> UpdateCurrentAsync(UpdateUserProfileRequest request, CancellationToken ct);
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct);
}
