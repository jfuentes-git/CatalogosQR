using CatalogosQR.Application.Common;
using CatalogosQR.Application.Payments;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace CatalogosQR.Infrastructure.Payments;

public sealed class MercadoPagoPaymentService(CatalogosQrDbContext db, ITenantContext tenantContext, IHttpClientFactory clients, IConfiguration configuration) : IMercadoPagoPaymentService
{

    public async Task<CheckoutPaymentResult> CreateAsync(CreateMercadoPagoRequest request, CancellationToken ct)
    {
        if (request.Method is not (PaymentMethod.MercadoPagoCard or PaymentMethod.MercadoPagoOxxo))
            throw new BusinessRuleException("El método de pago no pertenece a Mercado Pago.");

        var tenantId = tenantContext.TenantId ?? 
            throw new UnauthorizedAccessException("No hay un negocio activo.");

        var payment = new Payment 
                  {
                      TenantId = tenantId,
                      Amount = request.Amount,
                      Currency = "MXN",
                      Method = request.Method,
                      Provider = "MercadoPago",
                      Status = PaymentStatus.Pending,
                      ExternalReference = $"cqr-{Guid.NewGuid():N}" 
                  };
        db.Payments.Add(payment);
        db.PaymentEvents.Add
            (
            new PaymentEvent 
            { TenantId = tenantId,
                PaymentId = payment.Id, 
                ToStatus = PaymentStatus.Pending,
                Description = "Pago Mercado Pago creado." 
            });
        await db.SaveChangesAsync(ct);

        var token = configuration["MercadoPago:AccessToken"];

        if (string.IsNullOrWhiteSpace(token))
             throw new InvalidOperationException("Falta configurar MercadoPago:AccessToken.");
        var client = clients.CreateClient("MercadoPago");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = 
            new
            {
                items = new[] { new { title = request.Concept, quantity = 1, currency_id = "MXN", unit_price = request.Amount } },
                payer = new { email = request.PayerEmail.Trim() },
                external_reference = payment.ExternalReference,
                notification_url = configuration["MercadoPago:WebhookUrl"],
                payment_methods = request.Method == PaymentMethod.MercadoPagoOxxo ? new { excluded_payment_types = new[] { new { id = "credit_card" }, new { id = "debit_card" } } } : null,
                back_urls = new { success = configuration["MercadoPago:SuccessUrl"], failure = configuration["MercadoPago:FailureUrl"], pending = configuration["MercadoPago:PendingUrl"] },
                auto_return = "approved"
            };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });

        //Console.WriteLine("=== MERCADO PAGO PAYLOAD ===");
        //Console.WriteLine(json);

        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/checkout/preferences",content, ct);

        //using var response = await client.PostAsJsonAsync("/checkout/preferences", payload, ct);

        if (!response.IsSuccessStatusCode)
        {
            var providerDetail = await response.Content.ReadAsStringAsync(ct);
            payment.FailureReason = providerDetail.Length > 500 ? providerDetail[..500] : providerDetail;
            await db.SaveChangesAsync(ct);
            var safeDetail = providerDetail.Length > 300 ? providerDetail[..300] : providerDetail;
            throw new BusinessRuleException($"Mercado Pago rechazó el checkout ({(int)response.StatusCode}): {safeDetail}");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;

        payment.ExternalPreferenceId 
            = root.TryGetProperty("id", out var id) ? id.ToString() : null;

        payment.ExternalReference 
            = root.TryGetProperty("external_reference", out var reference) ? reference.GetString() : payment.ExternalReference;

        payment.ExpiresAtUtc
            = root.TryGetProperty("date_of_expiration", out var expiration)
            && expiration.ValueKind == JsonValueKind.String 
            && DateTime.TryParse(expiration.GetString(), out var expires) ? expires.ToUniversalTime() : null;

        await db.SaveChangesAsync(ct);

        return 
            new CheckoutPaymentResult
            (
                payment.Id, 
                payment.Status.ToString(), 
                root.TryGetProperty("init_point", out var initPoint) ? initPoint.GetString() : root.TryGetProperty("sandbox_init_point", out var sandbox) ? sandbox.GetString() : null,

                payment.ExternalReference,
                payment.ExpiresAtUtc
            );
    }

    public async Task ProcessWebhookAsync(PaymentWebhookRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Id)) 
            return;

        var token = configuration["MercadoPago:AccessToken"]; 
        if (string.IsNullOrWhiteSpace(token)) 
            return;
        var client = clients.CreateClient("MercadoPago");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync($"/v1/payments/{Uri.EscapeDataString(request.Id)}", ct);
        if (!response.IsSuccessStatusCode)
            return;

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;
        var externalReference = root.TryGetProperty("external_reference", out var referenceElement) ? referenceElement.GetString() : null;
        var payment = await db.Payments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Provider == "MercadoPago" && (x.ExternalPaymentId == request.Id || (externalReference != null && x.ExternalReference == externalReference)), ct);
        
        if (payment is null) 
            return;
        payment.ExternalPaymentId = request.Id;

        var status = root.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;
        var next = 
            status switch
            {
               "approved" => PaymentStatus.Approved,
               "rejected" => PaymentStatus.Rejected, 
               "cancelled" => PaymentStatus.Cancelled, 
               "refunded" => PaymentStatus.Refunded,
                _ => PaymentStatus.Pending
            };

        if (payment.Status == next) 
            return;

        var previous = payment.Status;
        payment.Status = next; 
        
        payment.PaidAtUtc = next == PaymentStatus.Approved ? DateTime.UtcNow : payment.PaidAtUtc; 
        payment.FailureReason = next == PaymentStatus.Rejected ? root.TryGetProperty("status_detail", out var detail) ? detail.GetString() : null : null;
       
        db.PaymentEvents.Add
            ( new PaymentEvent
            { 
                TenantId = payment.TenantId, 
                PaymentId = payment.Id,
                FromStatus = previous, 
                ToStatus = next,
                Description = $"Webhook Mercado Pago: {status}."
            });
      
        await db.SaveChangesAsync(ct);
    }
}
