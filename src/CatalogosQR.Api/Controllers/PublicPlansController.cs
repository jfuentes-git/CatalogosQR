using CatalogosQR.Application.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/plans/public")]
public sealed class PublicPlansController(IPublicPlanQueryService plans) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PublicPlanSummary>>> Get(CancellationToken ct) => Ok(await plans.GetPublishedPlansAsync(ct));
}
