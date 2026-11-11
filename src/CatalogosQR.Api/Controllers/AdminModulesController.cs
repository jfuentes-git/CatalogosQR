using System.Security.Claims;
using CatalogosQR.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "PlatformAdmin")]
[Route("api/admin/modules")]
public sealed class AdminModulesController(IPlatformModuleService modules) : ControllerBase
{
    [HttpGet("subscriptions")]
    public async Task<ActionResult<IReadOnlyList<AdminModuleSubscriptionSummary>>> Get([FromQuery] Guid? tenantId, CancellationToken ct) =>
        Ok(await modules.GetSubscriptionsAsync(tenantId, ct));

    [HttpPut("{tenantId:guid}/{moduleCode}")]
    public async Task<ActionResult<AdminModuleSubscriptionSummary>> Set(Guid tenantId, string moduleCode,
        SetModuleSubscriptionRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Unauthorized();
        return Ok(await modules.SetSubscriptionAsync(tenantId, moduleCode, request, actorId, ct));
    }
}
