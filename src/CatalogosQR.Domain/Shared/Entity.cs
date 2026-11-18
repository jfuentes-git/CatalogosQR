namespace CatalogosQR.Domain.Shared;

public abstract class TenantEntity : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public interface ITenantOwned { Guid TenantId { get; set; } }

public enum TenantStatus : byte { Active, Suspended, Closed }
public enum CatalogStatus : byte { Draft, Published, Archived }
public enum ProductStatus : byte { Draft, Active, Archived }
public enum SubscriptionStatus : byte { PendingActivation, Active, PastDue, Suspended, Canceled, Expired }
public enum PaymentStatus : byte { Submitted, UnderReview, Verified, Rejected, Refunded, PartiallyRefunded, Pending, Approved, Cancelled, Expired }
public enum PaymentMethod : byte { BankTransfer, MercadoPagoCard, MercadoPagoOxxo }
public enum InvoiceOrigin : byte { External, PlatformPac }
public enum InvoiceStatus : byte { Captured, Issued, CancelRequested, Canceled, Failed }

