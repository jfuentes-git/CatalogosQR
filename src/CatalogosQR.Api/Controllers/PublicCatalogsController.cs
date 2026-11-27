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
    public async Task<IActionResult> GetQr(string slug, [FromQuery] string? baseUrl, CancellationToken ct)
    {
        var resolvedBaseUrl = ResolveBaseUrl(baseUrl);
        return Content(await qr.GetCatalogQrSvgAsync(slug, resolvedBaseUrl, ct), "image/svg+xml; charset=utf-8");
    }

    private string? ResolveBaseUrl(string? requestedBaseUrl)
    {
        if (!string.IsNullOrWhiteSpace(requestedBaseUrl) && Uri.TryCreate(requestedBaseUrl, UriKind.Absolute, out var requestedUri))
        {
            return requestedUri.GetLeftPart(UriPartial.Authority);
        }

        if (Request.Headers.TryGetValue("Origin", out var origin) && !string.IsNullOrWhiteSpace(origin) && Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
        {
            return originUri.GetLeftPart(UriPartial.Authority);
        }

        if (Request.Headers.TryGetValue("Referer", out var referer) && !string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
        {
            return refererUri.GetLeftPart(UriPartial.Authority);
        }

        return null;
    }
}
