using System.ComponentModel.DataAnnotations;
using CatalogosQR.Api.Security;
using CatalogosQR.Application.Catalogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("CATALOGS")]
[Route("api/catalogs")]
public sealed class CatalogsController(ICatalogService catalogs, ICatalogMediaService media) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CatalogSummary>>> Get(CancellationToken ct) => Ok(await catalogs.GetCatalogsAsync(ct));

    [HttpGet("usage")]
    public async Task<ActionResult<CatalogUsageSummary>> Usage(CancellationToken ct) => Ok(await catalogs.GetUsageSummaryAsync(ct));

    [HttpPost]
    public async Task<ActionResult<CatalogSummary>> Create(CreateCatalogRequest request, CancellationToken ct)
    {
        var result = await catalogs.CreateCatalogAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{catalogId:guid}")]
    public async Task<ActionResult<CatalogSummary>> Update(Guid catalogId, UpdateCatalogRequest request, CancellationToken ct) => Ok(await catalogs.UpdateCatalogAsync(catalogId, request, ct));

    [HttpPost("{catalogId:guid}/publish")]
    public async Task<ActionResult<CatalogSummary>> Publish(Guid catalogId, CancellationToken ct) => Ok(await catalogs.PublishCatalogAsync(catalogId, ct));

    [HttpPost("{catalogId:guid}/unpublish")]
    public async Task<ActionResult<CatalogSummary>> Unpublish(Guid catalogId, CancellationToken ct) => Ok(await catalogs.UnpublishCatalogAsync(catalogId, ct));

    [HttpDelete("{catalogId:guid}")]
    public async Task<IActionResult> ArchiveCatalog(Guid catalogId, CancellationToken ct) { await catalogs.ArchiveCatalogAsync(catalogId, ct); return NoContent(); }

    [HttpGet("{catalogId:guid}/categories")]
    public async Task<ActionResult<IReadOnlyList<CategorySummary>>> Categories(Guid catalogId, CancellationToken ct) => Ok(await catalogs.GetCategoriesAsync(catalogId, ct));

    [HttpPost("{catalogId:guid}/categories")]
    public async Task<ActionResult<CategorySummary>> CreateCategory(Guid catalogId, CreateCategoryRequest request, CancellationToken ct)
    {
        var result = await catalogs.CreateCategoryAsync(catalogId, request, ct);
        return Created($"/api/catalogs/{catalogId}/categories/{result.Id}", result);
    }

    [HttpPut("{catalogId:guid}/categories/{categoryId:guid}")]
    public async Task<ActionResult<CategorySummary>> UpdateCategory(Guid catalogId, Guid categoryId, CreateCategoryRequest request, CancellationToken ct) => Ok(await catalogs.UpdateCategoryAsync(catalogId, categoryId, request, ct));

    [HttpDelete("{catalogId:guid}/categories/{categoryId:guid}")]
    public async Task<IActionResult> DeactivateCategory(Guid catalogId, Guid categoryId, CancellationToken ct) { await catalogs.DeactivateCategoryAsync(catalogId, categoryId, ct); return NoContent(); }

    [HttpGet("next-sku")]
    public async Task<ActionResult<NextSkuSummary>> NextSku(CancellationToken ct) => Ok(await catalogs.GetNextSkuAsync(ct));

    [HttpGet("{catalogId:guid}/products")]
    public async Task<ActionResult<IReadOnlyList<ProductSummary>>> Products(Guid catalogId, CancellationToken ct) => Ok(await catalogs.GetProductsAsync(catalogId, ct));

    [HttpPost("{catalogId:guid}/products")]
    public async Task<ActionResult<ProductSummary>> CreateProduct(Guid catalogId, CreateProductRequest request, CancellationToken ct)
    {
        var result = await catalogs.CreateProductAsync(catalogId, request, ct);
        return Created($"/api/catalogs/{catalogId}/products/{result.Id}", result);
    }

    [HttpPut("{catalogId:guid}/products/{productId:guid}")]
    public async Task<ActionResult<ProductSummary>> UpdateProduct(Guid catalogId, Guid productId, UpdateProductRequest request, CancellationToken ct) => Ok(await catalogs.UpdateProductAsync(catalogId, productId, request, ct));

    [HttpDelete("{catalogId:guid}/products/{productId:guid}")]
    public async Task<IActionResult> ArchiveProduct(Guid catalogId, Guid productId, CancellationToken ct) { await catalogs.ArchiveProductAsync(catalogId, productId, ct); return NoContent(); }

    [HttpPost("{catalogId:guid}/products/link")]
    public async Task<ActionResult<ProductSummary>> LinkProduct(Guid catalogId, LinkCatalogProductRequest request, CancellationToken ct) =>
        Ok(await catalogs.LinkProductToCatalogAsync(catalogId, request, ct));

    [HttpDelete("{catalogId:guid}/products/{productId:guid}/link")]
    public async Task<IActionResult> UnlinkProduct(Guid catalogId, Guid productId, CancellationToken ct)
    {
        await catalogs.UnlinkProductFromCatalogAsync(catalogId, productId, ct);
        return NoContent();
    }

    [HttpPost("products/{productId:guid}/images")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<ImageUploadResult>> UploadImage(Guid productId, [Required] IFormFile file, [MaxLength(250)] string? altText, CancellationToken ct)
    {
        if (file.Length is 0 or > 5 * 1024 * 1024) return BadRequest(new ProblemDetails { Status = 400, Title = "La imagen debe medir entre 1 byte y 5 MB." });
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await input.CopyToAsync(buffer, ct);
        var result = await media.AddProductImageAsync(productId, buffer.ToArray(), file.ContentType, altText, ct);
        return Created(result.Url, result);
    }

    [HttpPut("products/{productId:guid}/images/{imageId:guid}/primary")]
    public async Task<IActionResult> SetPrimaryImage(Guid productId, Guid imageId, CancellationToken ct) { await media.SetPrimaryProductImageAsync(productId, imageId, ct); return NoContent(); }

    [HttpDelete("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> DeleteImage(Guid productId, Guid imageId, CancellationToken ct) { await media.DeleteProductImageAsync(productId, imageId, ct); return NoContent(); }

    [AllowAnonymous]
    [HttpGet("images/{imageId:guid}")]
    public async Task<IActionResult> Image(Guid imageId, CancellationToken ct)
    {
        var (stream, contentType) = await media.OpenImageAsync(imageId, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, contentType, enableRangeProcessing: true);
    }
}
