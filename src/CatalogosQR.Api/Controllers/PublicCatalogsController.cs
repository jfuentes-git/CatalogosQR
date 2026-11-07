using CatalogosQR.Application.Catalogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/public/catalogs")]
public sealed class PublicCatalogsController(ICatalogService catalogs, IQrCodeService qr) : ControllerBase
{
    [HttpGet("{slug}")]
    public async Task<ActionResult<PublicCatalog>> Get(string slug, CancellationToken ct) => Ok(await catalogs.GetPublicCatalogAsync(slug, ct));

    [HttpGet("{slug}/qr.svg")]
    public async Task<IActionResult> GetQr(string slug, CancellationToken ct) => Content(await qr.GetCatalogQrSvgAsync(slug, ct), "image/svg+xml; charset=utf-8");
}
