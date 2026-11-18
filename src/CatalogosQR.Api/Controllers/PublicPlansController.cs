using CatalogosQR.Application.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/plans/public")]
public sealed class PublicPlansController(IPublicPlanQueryService plans, IExchangeRateService exchangeRates) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PublicPlanSummary>>> Get(CancellationToken ct) => Ok(await plans.GetPublishedPlansAsync(ct));

    [HttpGet("exchange-rate/usd-mxn")]
    public async Task<ActionResult<ExchangeRateSummary>> ExchangeRate(CancellationToken ct) => Ok(await exchangeRates.GetUsdMxnAsync(ct));
}
