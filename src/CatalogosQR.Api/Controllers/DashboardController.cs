using CatalogosQR.Api.Security;
using CatalogosQR.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("DASHBOARD")]
[Route("api/dashboard")]
public sealed class DashboardController(IDashboardAnalyticsService analytics) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<DashboardOverviewResponse>> Overview([FromQuery] string? range, CancellationToken ct) =>
        Ok(await analytics.GetOverviewAsync(range, ct));
}
