using System.ComponentModel.DataAnnotations;
using CatalogosQR.Api.Security;
using CatalogosQR.Application.Catalogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("CATALOGS")]
[Route("api/catalogs/{catalogId:guid}/design")]
public sealed class CatalogDesignsController(ICatalogDesignService designs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CatalogDesignDetails>> Get(Guid catalogId, CancellationToken ct) => Ok(await designs.GetAsync(catalogId, ct));

    [HttpPut]
    public async Task<ActionResult<CatalogDesignDetails>> Update(Guid catalogId, [FromBody] UpdateCatalogDesignRequest request, CancellationToken ct) => Ok(await designs.UpdateAsync(catalogId, request, ct));

    [HttpPost("logo")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<CatalogLogoUpload>> UploadLogo(Guid catalogId, [Required] IFormFile file, CancellationToken ct)
    {
        if (file.Length is 0 or > 5 * 1024 * 1024) return BadRequest(new ProblemDetails { Status = 400, Title = "El logo debe medir entre 1 byte y 5 MB." });
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await input.CopyToAsync(buffer, ct);
        var result = await designs.UploadLogoAsync(catalogId, buffer.ToArray(), file.ContentType, ct);
        return Created(result.Url, result);
    }
}

[ApiController]
[AllowAnonymous]
[Route("api/catalogs/design-assets")]
public sealed class CatalogDesignAssetsController(ICatalogDesignService designs) : ControllerBase
{
    [HttpGet("{designId:guid}")]
    public async Task<IActionResult> Get(Guid designId, CancellationToken ct)
    {
        var (stream, contentType) = await designs.OpenLogoAsync(designId, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        
        return File(stream, contentType, enableRangeProcessing: true);
    }
}
