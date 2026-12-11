using CatalogosQR.Api.Security;
using CatalogosQR.Application.Catalogs;
using CatalogosQR.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[Route("api/business/contact")]
public sealed class BusinessContactController(IOrderService orders, ICatalogService catalogs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BusinessContactSummary>> Get(CancellationToken ct) => Ok(await orders.GetBusinessContactAsync(ct));

    [HttpPut]
    [RequireTenantOwner]
    public async Task<ActionResult<BusinessContactSummary>> Update(UpdateBusinessContactRequest request, CancellationToken ct) =>
        Ok(await orders.UpdateBusinessContactAsync(request, ct));

    [HttpPut("delivery-tariffs")]
    [RequireTenantOwner]
    public async Task<ActionResult<BusinessContactSummary>> UpdateDeliveryTariffs(UpdateBusinessDeliveryTariffsRequest request, CancellationToken ct) =>
        Ok(await orders.UpdateBusinessDeliveryTariffsAsync(request, ct));

    [HttpPut("fulfillment-methods")]
    [RequireTenantOwner]
    public async Task<ActionResult<BusinessContactSummary>> UpdateFulfillmentMethods(UpdateBusinessFulfillmentMethodsRequest request, CancellationToken ct) =>
        Ok(await orders.UpdateBusinessFulfillmentMethodsAsync(request, ct));

    [HttpGet("/api/business/active-catalogs")]
    public async Task<ActionResult<IReadOnlyList<CatalogSummary>>> ActiveCatalogs(CancellationToken ct)
    {
        var all = await catalogs.GetCatalogsAsync(ct);
        var published = all.Where(x => string.Equals(x.Status, "Published", StringComparison.OrdinalIgnoreCase)).ToArray();
        return Ok(published);
    }
}
