using CatalogosQR.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public sealed class ProfileController(IUserProfileService profiles) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<UserProfileSummary>> Me(CancellationToken ct) =>
        Ok(await profiles.GetCurrentAsync(ct));

    [HttpPut("me")]
    public async Task<ActionResult<UserProfileSummary>> Update(UpdateUserProfileRequest request, CancellationToken ct) =>
        Ok(await profiles.UpdateCurrentAsync(request, ct));

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await profiles.ChangePasswordAsync(request, ct);
        return NoContent();
    }
}
