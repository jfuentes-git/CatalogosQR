using CatalogosQR.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[Route("api/business/contact")]
public sealed class BusinessContactController(IOrderService orders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BusinessContactSummary>> Get(CancellationToken ct) => Ok(await orders.GetBusinessContactAsync(ct));

    [HttpPut]
    public async Task<ActionResult<BusinessContactSummary>> Update(UpdateBusinessContactRequest request, CancellationToken ct) =>
        Ok(await orders.UpdateBusinessContactAsync(request, ct));
}
