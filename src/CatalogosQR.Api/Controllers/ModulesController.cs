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
}
