using CatalogosQR.Api.Security;
using CatalogosQR.Application.Orders;
using CatalogosQR.Domain.Commerce;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("ORDERS")]
[Route("api/orders")]
public sealed class OrdersController(IOrderService orders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderSummary>>> Get([FromQuery] OrderStatus? status, CancellationToken ct) => Ok(await orders.GetOrdersAsync(status, ct));

    [HttpGet("notifications")]
    public async Task<ActionResult<IReadOnlyList<BusinessNotificationSummary>>> Notifications([FromQuery] bool unreadOnly = false, CancellationToken ct = default) =>
        Ok(await orders.GetNotificationsAsync(unreadOnly, ct));

    [HttpPost("notifications/{notificationId:guid}/read")]
    public async Task<IActionResult> MarkNotificationRead(Guid notificationId, CancellationToken ct)
    {
        await orders.MarkNotificationReadAsync(notificationId, ct);
        return NoContent();
    }

    [HttpGet("{orderId:guid}")]
    public async Task<ActionResult<OrderSummary>> GetById(Guid orderId, CancellationToken ct) => Ok(await orders.GetOrderAsync(orderId, ct));

    [HttpGet("{orderId:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<OrderStatusHistoryItem>>> History(Guid orderId, CancellationToken ct) => Ok(await orders.GetHistoryAsync(orderId, ct));

    [HttpPost("{orderId:guid}/accept")]
    public async Task<ActionResult<OrderSummary>> Accept(Guid orderId, ChangeOrderStatusRequest request, CancellationToken ct) => Ok(await orders.ChangeStatusAsync(orderId, OrderStatus.Accepted, request.Note, ct));

    [HttpPost("{orderId:guid}/reject")]
    public async Task<ActionResult<OrderSummary>> Reject(Guid orderId, ChangeOrderStatusRequest request, CancellationToken ct) => Ok(await orders.ChangeStatusAsync(orderId, OrderStatus.Rejected, request.Note, ct));

    [HttpPost("{orderId:guid}/prepare")]
    public async Task<ActionResult<OrderSummary>> Prepare(Guid orderId, ChangeOrderStatusRequest request, CancellationToken ct) => Ok(await orders.ChangeStatusAsync(orderId, OrderStatus.Preparing, request.Note, ct));

    [HttpPost("{orderId:guid}/ready")]
    public async Task<ActionResult<OrderSummary>> Ready(Guid orderId, ChangeOrderStatusRequest request, CancellationToken ct) => Ok(await orders.ChangeStatusAsync(orderId, OrderStatus.Ready, request.Note, ct));

    [HttpPost("{orderId:guid}/deliver")]
    public async Task<ActionResult<OrderSummary>> Deliver(Guid orderId, ChangeOrderStatusRequest request, CancellationToken ct) => Ok(await orders.ChangeStatusAsync(orderId, OrderStatus.Delivered, request.Note, ct));

    [HttpPost("{orderId:guid}/cancel")]
    public async Task<ActionResult<OrderSummary>> Cancel(Guid orderId, ChangeOrderStatusRequest request, CancellationToken ct) => Ok(await orders.ChangeStatusAsync(orderId, OrderStatus.Canceled, request.Note, ct));
}
