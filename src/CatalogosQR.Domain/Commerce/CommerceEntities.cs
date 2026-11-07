using CatalogosQR.Domain.Shared;

namespace CatalogosQR.Domain.Commerce;

public sealed class SubscriptionPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal ActivationPrice { get; set; }
    public string Currency { get; set; } = "MXN";
    public byte BillingPeriod { get; set; }
    public int CatalogLimit { get; set; }
    public int CategoryLimit { get; set; }
    public int ProductLimit { get; set; }
    public bool IsFree { get; set; }
    public DateTime EffectiveFromUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EffectiveToUtc { get; set; }
    public bool IsPublished { get; set; }
}

public sealed class Subscription : TenantEntity, ITenantOwned
{
    public Guid SubscriptionPlanId { get; set; }
    public int PlanVersion { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public decimal PriceSnapshot { get; set; }
    public decimal ActivationPriceSnapshot { get; set; }
    public string Currency { get; set; } = "MXN";
    public byte BillingPeriod { get; set; }
    public SubscriptionStatus Status { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CurrentPeriodStartUtc { get; set; }
    public DateTime? CurrentPeriodEndUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public byte Source { get; set; }
}

public sealed class SubscriptionHistory : TenantEntity, ITenantOwned
{
    public Guid SubscriptionId { get; set; }
    public byte EventType { get; set; }
    public SubscriptionStatus? FromStatus { get; set; }
    public SubscriptionStatus? ToStatus { get; set; }
    public DateTime EffectiveAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? ActorUserId { get; set; }
    public string? Reason { get; set; }
}

public sealed class Payment : TenantEntity, ITenantOwned
{
    public Guid? SubscriptionId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "MXN";
    public PaymentMethod Method { get; set; } = PaymentMethod.BankTransfer;
    public PaymentStatus Status { get; set; } = PaymentStatus.Submitted;
    public DateTime? OccurredAtUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ValidatedAtUtc { get; set; }
    public Guid? ValidatedByUserId { get; set; }
    public string? ValidationNote { get; set; }
}

public sealed class PaymentReference : TenantEntity, ITenantOwned
{
    public Guid PaymentId { get; set; }
    public string ReferenceValue { get; set; } = string.Empty;
    public DateTime? ReferenceDateUtc { get; set; }
}

public sealed class PaymentEvent : TenantEntity, ITenantOwned
{
    public Guid PaymentId { get; set; }
    public PaymentStatus? FromStatus { get; set; }
    public PaymentStatus ToStatus { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? ActorUserId { get; set; }
    public string? Description { get; set; }
}

public sealed class BillingProfile : TenantEntity, ITenantOwned
{
    public string LegalName { get; set; } = string.Empty;
    public string TaxId { get; set; } = string.Empty;
    public string? TaxRegimeCode { get; set; }
    public string? CfdiUseCode { get; set; }
    public string? PostalCode { get; set; }
    public string? Email { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Invoice : TenantEntity, ITenantOwned
{
    public Guid? BillingProfileId { get; set; }
    public string? CfdiUuid { get; set; }
    public InvoiceOrigin Origin { get; set; } = InvoiceOrigin.External;
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Captured;
    public decimal Total { get; set; }
    public string Currency { get; set; } = "MXN";
    public DateTime? IssuedAtUtc { get; set; }
    public string? ProviderCode { get; set; }
    public string? ProviderDocumentId { get; set; }
}

public sealed class InvoiceEvent : TenantEntity, ITenantOwned
{
    public Guid InvoiceId { get; set; }
    public InvoiceStatus? FromStatus { get; set; }
    public InvoiceStatus ToStatus { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? ActorUserId { get; set; }
    public string? Message { get; set; }
}

