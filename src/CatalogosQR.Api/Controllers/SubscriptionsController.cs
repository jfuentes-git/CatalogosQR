using System.Security.Claims;
using CatalogosQR.Api.Security;
using CatalogosQR.Application.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/subscriptions")]
public sealed class SubscriptionsController(ISubscriptionService subscriptions) : ControllerBase
{
    [HttpGet("current")]
    [Authorize(Policy = "TenantMember")]
    public async Task<ActionResult<SubscriptionSummary>> Current(CancellationToken ct)
    {
        var subscription = await subscriptions.GetCurrentAsync(ct);
        return subscription is null ? NotFound() : Ok(subscription);
    }

    [HttpGet("history")]
    [Authorize(Policy = "TenantMember")]
    [RequireTenantOwner]
    public async Task<ActionResult<IReadOnlyList<SubscriptionHistoryItem>>> History(CancellationToken ct) => Ok(await subscriptions.GetHistoryAsync(ct));

    [HttpGet("/api/admin/subscriptions")]
    [Authorize(Policy = "PlatformAdmin")]
    public async Task<ActionResult<IReadOnlyList<AdminSubscriptionItem>>> AdminList(CancellationToken ct) => Ok(await subscriptions.GetAdminListAsync(ct));

    [HttpPut("/api/admin/subscriptions/{subscriptionId:guid}/status")]
    [Authorize(Policy = "PlatformAdmin")]
    public async Task<ActionResult<SubscriptionSummary>> ChangeStatus(Guid subscriptionId, ChangeSubscriptionStatusRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Unauthorized();
        return Ok(await subscriptions.ChangeStatusAsync(subscriptionId, request, actorId, ct));
    }
}
