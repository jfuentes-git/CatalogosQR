using CatalogosQR.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/public/catalogs/{slug}/orders")]
public sealed class PublicOrdersController(IOrderService orders) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PublicOrderReceipt>> Create(string slug, CreatePublicOrderRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var result = await orders.CreatePublicOrderAsync(slug, idempotencyKey ?? string.Empty, request, ct);
        return Accepted(result);
    }
}
