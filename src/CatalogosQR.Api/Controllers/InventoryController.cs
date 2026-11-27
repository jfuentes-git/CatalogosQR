using CatalogosQR.Api.Security;
using CatalogosQR.Application.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("INVENTORY")]
[Route("api/inventory")]
public sealed class InventoryController(IInventoryService inventory) : ControllerBase
{
    [HttpGet("settings")]
    public async Task<ActionResult<InventorySettingsSummary>> Settings(CancellationToken ct) => Ok(await inventory.GetSettingsAsync(ct));

    [HttpPut("settings/control-stock")]
    public async Task<ActionResult<InventorySettingsSummary>> SetControlStock(UpdateStockControlRequest request, CancellationToken ct) =>
        Ok(await inventory.SetControlStockAsync(request.Enabled, ct));

    [HttpGet("items")]
    public async Task<ActionResult<IReadOnlyList<InventoryItemSummary>>> Items(CancellationToken ct) => Ok(await inventory.GetItemsAsync(ct));

    [HttpPut("products/{productId:guid}")]
    public async Task<ActionResult<InventoryItemSummary>> ConfigureProduct(Guid productId, ConfigureInventoryItemRequest request, CancellationToken ct) =>
        Ok(await inventory.ConfigureProductAsync(productId, request, ct));

    [HttpGet("products/{productId:guid}/movements")]
    public async Task<ActionResult<IReadOnlyList<InventoryMovementSummary>>> Movements(Guid productId, CancellationToken ct) =>
        Ok(await inventory.GetMovementsAsync(productId, ct));

    [HttpPost("products/{productId:guid}/movements")]
    public async Task<ActionResult<InventoryMovementSummary>> CreateMovement(Guid productId, CreateInventoryMovementRequest request, CancellationToken ct) =>
        Ok(await inventory.CreateMovementAsync(productId, request, ct));
}
