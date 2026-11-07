using System.Security.Claims;
using CatalogosQR.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/payments")]
public sealed class PaymentsController(IManualPaymentService payments) : ControllerBase
{
    [HttpPost("bank-transfers")]
    public async Task<ActionResult<PaymentReceipt>> SubmitTransfer(SubmitTransferRequest request, CancellationToken ct)
    {
        var result = await payments.SubmitTransferAsync(request, ct);
        return Accepted(result);
    }

    [HttpGet("admin/pending")]
    [Authorize(Policy = "PlatformAdmin")]
    public async Task<ActionResult<IReadOnlyList<PaymentReviewItem>>> Pending(CancellationToken ct) => Ok(await payments.GetPendingPaymentsAsync(ct));

    [HttpPost("admin/{paymentId:guid}/review")]
    [Authorize(Policy = "PlatformAdmin")]
    public async Task<ActionResult<PaymentReviewResult>> Review(Guid paymentId, ReviewPaymentRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Unauthorized();
        return Ok(await payments.ReviewAsync(paymentId, request, actorId, ct));
    }
}
