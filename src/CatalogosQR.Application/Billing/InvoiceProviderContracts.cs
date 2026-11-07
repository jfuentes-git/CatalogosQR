namespace CatalogosQR.Application.Billing;

public sealed record InvoiceLineRequest(string Description, decimal Quantity, decimal UnitAmount, string Currency);
public sealed record IssueInvoiceRequest(Guid TenantId, Guid BillingProfileId, string InvoiceCurrency, IReadOnlyList<InvoiceLineRequest> Lines, string IdempotencyKey);
public sealed record ProviderInvoiceResult(string ProviderCode, string ProviderDocumentId, string CfdiUuid, string XmlStorageKey, string PdfStorageKey, DateTime IssuedAtUtc);
public sealed record ProviderInvoiceStatus(string ProviderCode, string ProviderDocumentId, string Status, DateTime CheckedAtUtc);
public sealed record ProviderCancellationResult(string ProviderCode, string ProviderDocumentId, string Status, string? CancellationReasonCode, DateTime ProcessedAtUtc);

/// <summary>Future fiscal boundary. No PAC implementation is registered in the current release.</summary>
public interface IInvoiceProvider
{
    Task<ProviderInvoiceResult> IssueAsync(IssueInvoiceRequest request, CancellationToken cancellationToken);
    Task<ProviderInvoiceStatus> GetStatusAsync(string providerDocumentId, CancellationToken cancellationToken);
    Task<ProviderCancellationResult> CancelAsync(string providerDocumentId, string reasonCode, CancellationToken cancellationToken);
}
