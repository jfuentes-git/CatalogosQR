using System.Security.Claims;
using CatalogosQR.Api.Security;
using CatalogosQR.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[Route("api/modules")]
public sealed class ModulesController(IPlatformModuleService modules) : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<IReadOnlyList<TenantModuleSummary>>> Current(CancellationToken ct) => Ok(await modules.GetCurrentTenantSubscriptionsAsync(ct));

    [HttpPut("current")]
    [RequireTenantOwner]
    public async Task<ActionResult<IReadOnlyList<TenantModuleSummary>>> SaveCurrent([FromBody] SaveTenantModulesRequest request, CancellationToken ct)
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userId = Guid.TryParse(raw, out var parsed) ? parsed : throw new UnauthorizedAccessException("Usuario no identificado.");
        return Ok(await modules.SaveCurrentTenantModulesAsync(request, userId, ct));
    }
}
