using CatalogosQR.Api.Security;
using CatalogosQR.Application.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireTenantOwner]
[Route("api/business/schedule")]
public sealed class BusinessScheduleController(IBusinessScheduleService schedule) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BusinessScheduleResponse>> Get(
        [FromQuery] int? year,
        [FromQuery] int? month,
        CancellationToken ct) => Ok(await schedule.GetScheduleAsync(year, month, ct));

    [HttpPut("weekly")]
    public async Task<ActionResult<BusinessScheduleResponse>> SaveWeekly(
        [FromBody] SaveWeeklyScheduleRequest request,
        CancellationToken ct) => Ok(await schedule.SaveWeeklyScheduleAsync(request, ct));

    [HttpPut("overrides")]
    public async Task<ActionResult<BusinessScheduleOverrideDto>> SaveOverride(
        [FromBody] SaveScheduleOverrideRequest request,
        CancellationToken ct) => Ok(await schedule.SaveOverrideAsync(request, ct));

    [HttpDelete("overrides/{date}")]
    public async Task<IActionResult> DeleteOverride(string date, CancellationToken ct)
    {
        await schedule.DeleteOverrideAsync(date, ct);
        return NoContent();
    }
}
