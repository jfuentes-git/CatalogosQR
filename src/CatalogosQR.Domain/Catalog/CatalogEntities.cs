using CatalogosQR.Domain.Shared;

namespace CatalogosQR.Domain.Catalog;

public sealed class Catalog : TenantEntity, ITenantOwned
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CatalogStatus Status { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
}

public sealed class Category : TenantEntity, ITenantOwned
{
    public Guid CatalogId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Product : TenantEntity, ITenantOwned
{
    public Guid CatalogId { get; set; }
    public Guid? CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Sku { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "MXN";
    public ProductStatus Status { get; set; } = ProductStatus.Active;
    public int SortOrder { get; set; }
}

public sealed class ProductImage : TenantEntity, ITenantOwned
{
    public Guid ProductId { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
    public bool IsPrimary { get; set; }
}

public sealed class QrConfiguration : TenantEntity, ITenantOwned
{
    public Guid CatalogId { get; set; }
    public bool WatermarkEnabled { get; set; } = true;
    public string WatermarkText { get; set; } = "CatálogosQR";
    public byte ErrorCorrectionLevel { get; set; } = 1;
    public byte Format { get; set; } = 0;
    public bool IsActive { get; set; } = true;
}

