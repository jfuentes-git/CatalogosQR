using CatalogosQR.Api.Security;
using CatalogosQR.Application.Identity;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Route("api/tenant/invitations")]
public sealed class TenantInvitationsController(ITenantInvitationService invitations) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = "TenantMember")]
    [RequireTenantOwner]
    public async Task<ActionResult<TenantInvitationResult>> Create(CreateTenantInvitationRequest request, CancellationToken ct)
    {
        var invitation = await invitations.CreateAsync(request, ct);
        return Ok(invitation);
    }

    [HttpGet("pending")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<PendingTenantInvitation>>> Pending(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        return Ok(await invitations.GetPendingForUserAsync(userId, ct));
    }

    [HttpPost("pending/{invitationId:guid}/accept")]
    [Authorize]
    public async Task<ActionResult<TenantInvitationAccepted>> AcceptPending(Guid invitationId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        return Ok(await invitations.AcceptPendingAsync(invitationId, userId, ct));
    }

    [HttpPost("pending/{invitationId:guid}/reject")]
    [Authorize]
    public async Task<IActionResult> RejectPending(Guid invitationId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        await invitations.RejectPendingAsync(invitationId, userId, ct);
        return NoContent();
    }

    [HttpPost("accept")]
    [AllowAnonymous]
    public async Task<ActionResult<TenantInvitationAccepted>> Accept(AcceptTenantInvitationRequest request, CancellationToken ct)
    {
        var result = await invitations.AcceptAsync(request, ct);
        return Ok(result);
    }

    [HttpPost("accept-existing")]
    [Authorize(Policy = "TenantMember")]
    public async Task<ActionResult<TenantInvitationAccepted>> AcceptExisting([FromBody] string token, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        return Ok(await invitations.AcceptForExistingUserAsync(token, userId, ct));
    }
}
