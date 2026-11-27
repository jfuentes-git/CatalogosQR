using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Identity;

public sealed record TeamMemberSummary(
    Guid UserId,
    string DisplayName,
    string Email,
    string? PhoneNumber,
    string? JobTitle,
    Guid RoleId,
    string RoleCode,
    string RoleName,
    bool IsOwner,
    bool IsActive,
    DateTime JoinedAtUtc);

public sealed record TeamPendingInvitationSummary(
    Guid InvitationId,
    string Email,
    Guid RoleId,
    string RoleName,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);

public sealed record TeamSeatsSummary(
    string PlanName,
    int UserLimit,
    int ActiveUsers,
    int PendingInvitations,
    int OccupiedSeats,
    int? AvailableSeats);

public sealed record TeamOverviewResponse(
    TeamSeatsSummary Seats,
    IReadOnlyList<TeamMemberSummary> Members,
    IReadOnlyList<TeamPendingInvitationSummary> PendingInvitations);

public sealed class ToggleMemberStatusRequest
{
    public bool IsActive { get; init; }
}

public sealed class UpdateMemberRoleRequest
{
    [Required] public Guid RoleId { get; init; }
}

public sealed class UpdateMemberJobTitleRequest
{
    [MaxLength(80)] public string? JobTitle { get; init; }
}

public sealed class TransferOwnershipRequest
{
    [Required] public Guid TargetUserId { get; init; }
}

public sealed record TenantRoleSummary(
    Guid RoleId,
    string Code,
    string Name,
    bool IsSystem,
    bool IsOwner,
    bool IsGeneral,
    IReadOnlyList<string> ModuleCodes,
    int AssignedUsersCount);

public sealed class SaveTenantRoleRequest
{
    [Required, MaxLength(120)] public string Name { get; init; } = string.Empty;
    public IReadOnlyList<string> ModuleCodes { get; init; } = [];
}

public interface ITeamManagementService
{
    Task<TeamOverviewResponse> GetOverviewAsync(CancellationToken ct);
    Task<TeamMemberSummary> SetMemberActiveAsync(Guid memberUserId, bool isActive, CancellationToken ct);
    Task<TeamMemberSummary> AssignMemberRoleAsync(Guid memberUserId, Guid roleId, CancellationToken ct);
    Task<TeamMemberSummary> UpdateMemberJobTitleAsync(Guid memberUserId, string? jobTitle, CancellationToken ct);
    Task TransferOwnershipAsync(Guid targetUserId, CancellationToken ct);
    Task RevokeInvitationAsync(Guid invitationId, CancellationToken ct);
    Task<IReadOnlyList<TenantRoleSummary>> GetRolesAsync(CancellationToken ct);
    Task<TenantRoleSummary> CreateRoleAsync(SaveTenantRoleRequest request, CancellationToken ct);
    Task<TenantRoleSummary> UpdateRoleAsync(Guid roleId, SaveTenantRoleRequest request, CancellationToken ct);
    Task DeleteRoleAsync(Guid roleId, CancellationToken ct);
    Task<IReadOnlyList<TenantRoleSummary>> SeedSuggestedRolesAsync(CancellationToken ct);
}
