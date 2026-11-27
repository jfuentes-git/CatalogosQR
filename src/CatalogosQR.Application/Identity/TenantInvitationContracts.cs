using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Identity;

public sealed class CreateTenantInvitationRequest
{
    [Required, EmailAddress, MaxLength(254)] public string Email { get; init; } = string.Empty;
    public Guid? RoleId { get; init; }
}

public sealed class AcceptTenantInvitationRequest
{
    [Required, MaxLength(128)] public string Token { get; init; } = string.Empty;
    [Required, EmailAddress, MaxLength(254)] public string Email { get; init; } = string.Empty;
    [Required, MaxLength(160)] public string DisplayName { get; init; } = string.Empty;
    [Required, MinLength(10)] public string Password { get; init; } = string.Empty;
}

public sealed record TenantInvitationResult(Guid InvitationId, string Email, string Token, DateTime ExpiresAtUtc, int UserLimit, int ActiveUsers);
public sealed record TenantInvitationAccepted(Guid UserId, Guid TenantId, DateTime JoinedAtUtc);
public sealed record PendingTenantInvitation(Guid InvitationId, string BusinessName, DateTime CreatedAtUtc, DateTime ExpiresAtUtc);

public interface ITenantInvitationService
{
    Task<TenantInvitationResult> CreateAsync(CreateTenantInvitationRequest request, CancellationToken ct);
    Task<TenantInvitationAccepted> AcceptAsync(AcceptTenantInvitationRequest request, CancellationToken ct);
    Task<TenantInvitationAccepted> AcceptForExistingUserAsync(string token, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<PendingTenantInvitation>> GetPendingForUserAsync(Guid userId, CancellationToken ct);
    Task<TenantInvitationAccepted> AcceptPendingAsync(Guid invitationId, Guid userId, CancellationToken ct);
    Task RejectPendingAsync(Guid invitationId, Guid userId, CancellationToken ct);
}
