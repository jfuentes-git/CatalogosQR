using CatalogosQR.Api.Security;
using CatalogosQR.Application.Cashier;
using CatalogosQR.Domain.Commerce;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("CASHIER")]
[Route("api/cashier")]
public sealed class CashierController(ICashierService cashier) : ControllerBase
{
    [HttpGet("orders")]
    public async Task<ActionResult<IReadOnlyList<CashierOrderSummary>>> Orders(
        [FromQuery] OrderPaymentStatus? paymentStatus,
        [FromQuery] string? search,
        CancellationToken ct) =>
        Ok(await cashier.GetOrdersAsync(paymentStatus, search, ct));

    [HttpPost("orders/{orderId:guid}/pay")]
    public async Task<ActionResult<CashierOrderSummary>> RegisterPayment(
        Guid orderId,
        [FromBody] RegisterCashPaymentRequest request,
        CancellationToken ct) =>
        Ok(await cashier.RegisterPaymentAsync(orderId, request, ct));

    [HttpGet("daily-cut")]
    public async Task<ActionResult<DailyCashCutSummary>> DailyCut(
        [FromQuery] DateOnly? date,
        [FromQuery] string? registerCode,
        CancellationToken ct) =>
        Ok(await cashier.GetDailyCutAsync(date, registerCode, ct));

    [HttpPost("sessions/open")]
    public async Task<ActionResult<CashRegisterCutSummary>> OpenSession(
        [FromBody] OpenCashSessionRequest request,
        CancellationToken ct) =>
        Ok(await cashier.OpenSessionAsync(request, ct));

    [HttpPost("sessions/{sessionId:guid}/handover")]
    public async Task<ActionResult<CashRegisterCutSummary>> HandoverSession(
        Guid sessionId,
        [FromBody] HandoverCashSessionRequest request,
        CancellationToken ct) =>
        Ok(await cashier.HandoverSessionAsync(sessionId, request, ct));

    [HttpPost("sessions/{sessionId:guid}/movements")]
    public async Task<ActionResult<CashRegisterMovementSummary>> RegisterMovement(
        Guid sessionId,
        [FromBody] RegisterCashMovementRequest request,
        CancellationToken ct) =>
        Ok(await cashier.RegisterMovementAsync(sessionId, request, ct));

    [HttpPost("daily-cut/close")]
    public async Task<ActionResult<CashRegisterCutSummary>> CloseDailyCut(
        [FromBody] CloseCashCutRequest request,
        CancellationToken ct) =>
        Ok(await cashier.CloseDailyCutAsync(request, ct));

    [HttpGet("daily-cut/history")]
    public async Task<ActionResult<IReadOnlyList<CashRegisterCutSummary>>> CutHistory(
        [FromQuery] DateOnly? date,
        [FromQuery] string? registerCode,
        CancellationToken ct) =>
        Ok(await cashier.GetCutHistoryAsync(date, registerCode, ct));

    [HttpGet("registers")]
    public async Task<ActionResult<CashRegistersOverview>> Registers(CancellationToken ct) =>
        Ok(await cashier.GetRegistersOverviewAsync(ct));

    [HttpPost("registers")]
    [RequireTenantOwner]
    public async Task<ActionResult<CashRegisterSummary>> CreateRegister(
        [FromBody] CreateCashRegisterRequest request,
        CancellationToken ct) =>
        Ok(await cashier.CreateRegisterAsync(request, ct));

    [HttpPut("registers/{registerId:guid}")]
    [RequireTenantOwner]
    public async Task<ActionResult<CashRegisterSummary>> UpdateRegister(
        Guid registerId,
        [FromBody] UpdateCashRegisterRequest request,
        CancellationToken ct) =>
        Ok(await cashier.UpdateRegisterAsync(registerId, request, ct));
}
