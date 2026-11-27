using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CatalogosQR.Application.Payments;
using CatalogosQR.Api.Contracts;
using CatalogosQR.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/payments")]
public sealed class PaymentsController(IManualPaymentService payments, IConfiguration configuration) : ControllerBase
{
    [HttpPost("mercadopago/checkout")]
    [RequireTenantOwner]
    public async Task<ActionResult<CheckoutPaymentResult>> CreateMercadoPago
    (

        CreateMercadoPagoRequest request,[FromServices] IMercadoPagoPaymentService mercadoPago, CancellationToken ct) => Accepted(await mercadoPago.CreateAsync(request, ct)

    );

    [AllowAnonymous]
    [HttpPost("webhooks/mercadopago")]
    public async Task<IActionResult> MercadoPagoWebhook(
        [FromBody] MercadoPagoWebhookPayload request,
        [FromQuery] string? id,
        [FromQuery] string? topic,
        [FromServices] IMercadoPagoPaymentService mercadoPago,
        CancellationToken ct)
    {
        // Mercado Pago puede enviar merchant_order mediante IPN sin firma.
        // No se procesa como pago ni se usa para activar suscripciones.
        var eventType = topic ?? request.Type;

        if (string.Equals(eventType, "merchant_order", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(eventType, "topic_merchant_order_wh", StringComparison.OrdinalIgnoreCase)
            )
            return Ok();

        // Solo los eventos de pago pasan por la validación HMAC.
        if (!string.Equals(eventType, "payment", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(eventType, "payment.created", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(eventType, "payment.updated", StringComparison.OrdinalIgnoreCase))
            return Ok();

        var secret = configuration["MercadoPago:WebhookSecret"];

        if (string.IsNullOrWhiteSpace(secret))
            return Problem(statusCode: 503, title: "Webhook no configurado.");

        var signature = Request.Headers["x-signature"].FirstOrDefault();
        var requestId = Request.Headers["x-request-id"].FirstOrDefault(); 

        var dataId = request.Data?.Id ?? request.DataId ?? id ?? request.Id;

        if (string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(requestId) || string.IsNullOrWhiteSpace(dataId))
            return Unauthorized();

        var parts = signature.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1], StringComparer.OrdinalIgnoreCase);
        if (!parts.TryGetValue("ts", out var ts) || !parts.TryGetValue("v1", out var v1)) 
            return Unauthorized();

        var manifest = $"id:{dataId};request-id:{requestId};ts:{ts};";
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest))).ToLowerInvariant();

        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(v1))) 
            return Unauthorized();

        var requestnew = new PaymentWebhookRequest(
            request.Data?.Id ?? id ?? request.Id,
            request.Type,
            request.Action,
            request.Data is null ? null : new PaymentWebhookData(request.Data.Id),
            request.DataId);

        await mercadoPago.ProcessWebhookAsync(requestnew, ct);
        return Ok();
    }
    [HttpPost("bank-transfers")]
    [RequireTenantOwner]
    public async Task<ActionResult<PaymentReceipt>> SubmitTransfer(SubmitTransferRequest request, CancellationToken ct)
    {
        var result = await payments.SubmitTransferAsync(request, ct);
        return Accepted(result);
    }

    [HttpGet("history")]
    [Authorize(Policy = "TenantMember")]
    [RequireTenantOwner]
    public async Task<ActionResult<IReadOnlyList<TenantPaymentItem>>> History(CancellationToken ct)
        => Ok(await payments.GetTenantPaymentHistoryAsync(ct));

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
