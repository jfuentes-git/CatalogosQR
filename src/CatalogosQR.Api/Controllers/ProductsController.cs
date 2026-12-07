using CatalogosQR.Api.Security;
using CatalogosQR.Application.Catalogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("CATALOGS")]
[Route("api/products")]
public sealed class ProductsController(ICatalogService catalogs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<MasterProductListResponse>> List(CancellationToken ct) =>
        Ok(await catalogs.GetMasterProductsAsync(ct));

    [HttpPost]
    public async Task<ActionResult<MasterProductSummary>> Create(CreateProductRequest request, CancellationToken ct)
    {
        var created = await catalogs.CreateMasterProductAsync(request, ct);
        return Created($"/api/products/{created.Id}", created);
    }

    [HttpPut("{productId:guid}")]
    public async Task<ActionResult<MasterProductSummary>> Update(Guid productId, UpdateProductRequest request, CancellationToken ct) =>
        Ok(await catalogs.UpdateMasterProductAsync(productId, request, ct));

    [HttpDelete("{productId:guid}")]
    public async Task<IActionResult> Archive(Guid productId, CancellationToken ct)
    {
        await catalogs.ArchiveMasterProductAsync(productId, ct);
        return NoContent();
    }
}
