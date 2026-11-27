using CatalogosQR.Api.Security;
using CatalogosQR.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireTenantOwner]
[Route("api/team")]
public sealed class TeamController(ITeamManagementService team) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TeamOverviewResponse>> Overview(CancellationToken ct) =>
        Ok(await team.GetOverviewAsync(ct));

    [HttpPut("members/{memberUserId:guid}/status")]
    public async Task<ActionResult<TeamMemberSummary>> SetStatus(Guid memberUserId, ToggleMemberStatusRequest request, CancellationToken ct) =>
        Ok(await team.SetMemberActiveAsync(memberUserId, request.IsActive, ct));

    [HttpPut("members/{memberUserId:guid}/role")]
    public async Task<ActionResult<TeamMemberSummary>> AssignRole(Guid memberUserId, UpdateMemberRoleRequest request, CancellationToken ct) =>
        Ok(await team.AssignMemberRoleAsync(memberUserId, request.RoleId, ct));

    [HttpPut("members/{memberUserId:guid}/job-title")]
    public async Task<ActionResult<TeamMemberSummary>> UpdateJobTitle(Guid memberUserId, UpdateMemberJobTitleRequest request, CancellationToken ct) =>
        Ok(await team.UpdateMemberJobTitleAsync(memberUserId, request.JobTitle, ct));

    [HttpPost("transfer-ownership")]
    public async Task<IActionResult> TransferOwnership(TransferOwnershipRequest request, CancellationToken ct)
    {
        await team.TransferOwnershipAsync(request.TargetUserId, ct);
        return NoContent();
    }

    [HttpDelete("invitations/{invitationId:guid}")]
    public async Task<IActionResult> RevokeInvitation(Guid invitationId, CancellationToken ct)
    {
        await team.RevokeInvitationAsync(invitationId, ct);
        return NoContent();
    }

    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<TenantRoleSummary>>> Roles(CancellationToken ct) =>
        Ok(await team.GetRolesAsync(ct));

    [HttpPost("roles")]
    public async Task<ActionResult<TenantRoleSummary>> CreateRole(SaveTenantRoleRequest request, CancellationToken ct) =>
        Ok(await team.CreateRoleAsync(request, ct));

    [HttpPut("roles/{roleId:guid}")]
    public async Task<ActionResult<TenantRoleSummary>> UpdateRole(Guid roleId, SaveTenantRoleRequest request, CancellationToken ct) =>
        Ok(await team.UpdateRoleAsync(roleId, request, ct));

    [HttpDelete("roles/{roleId:guid}")]
    public async Task<IActionResult> DeleteRole(Guid roleId, CancellationToken ct)
    {
        await team.DeleteRoleAsync(roleId, ct);
        return NoContent();
    }

    [HttpPost("roles/suggested")]
    public async Task<ActionResult<IReadOnlyList<TenantRoleSummary>>> SeedSuggestedRoles(CancellationToken ct) =>
        Ok(await team.SeedSuggestedRolesAsync(ct));
}
