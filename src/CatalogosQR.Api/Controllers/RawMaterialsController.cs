using CatalogosQR.Api.Security;
using CatalogosQR.Application.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[Route("api/raw-materials")]
public sealed class RawMaterialsController(IInventoryService inventory) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<RawMaterialListResponse>> List(CancellationToken ct) =>
        Ok(await inventory.GetRawMaterialsAsync(ct));

    [HttpPost]
    public async Task<ActionResult<RawMaterialSummary>> Create(CreateRawMaterialRequest request, CancellationToken ct)
    {
        var created = await inventory.CreateRawMaterialAsync(request, ct);
        return Created($"/api/raw-materials/{created.Id}", created);
    }

    [HttpPut("{rawMaterialId:guid}")]
    public async Task<ActionResult<RawMaterialSummary>> Update(Guid rawMaterialId, UpdateRawMaterialRequest request, CancellationToken ct) =>
        Ok(await inventory.UpdateRawMaterialAsync(rawMaterialId, request, ct));

    [HttpGet("{rawMaterialId:guid}/movements")]
    [RequireModuleAccess("INVENTORY")]
    public async Task<ActionResult<IReadOnlyList<RawMaterialMovementSummary>>> Movements(Guid rawMaterialId, CancellationToken ct) =>
        Ok(await inventory.GetRawMaterialMovementsAsync(rawMaterialId, ct));

    [HttpPost("{rawMaterialId:guid}/movements")]
    [RequireModuleAccess("INVENTORY")]
    public async Task<ActionResult<RawMaterialMovementSummary>> CreateMovement(Guid rawMaterialId, CreateRawMaterialMovementRequest request, CancellationToken ct) =>
        Ok(await inventory.CreateRawMaterialMovementAsync(rawMaterialId, request, ct));
}
