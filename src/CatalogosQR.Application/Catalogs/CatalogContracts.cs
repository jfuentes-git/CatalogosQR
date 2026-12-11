using System.ComponentModel.DataAnnotations;
using CatalogosQR.Application.Business;

namespace CatalogosQR.Application.Catalogs;

public sealed class CreateCatalogRequest
{
    [Required, MaxLength(160)] public string Name { get; init; } = string.Empty;
    [MaxLength(1000)] public string? Description { get; init; }
    [Required, MaxLength(100)] public string Slug { get; init; } = string.Empty;
}

public sealed class UpdateCatalogRequest
{
    [Required, MaxLength(160)] public string Name { get; init; } = string.Empty;
    [MaxLength(1000)] public string? Description { get; init; }
}

public sealed class CreateCategoryRequest
{
    [Required, MaxLength(100)] public string Name { get; init; } = string.Empty;
    public int SortOrder { get; init; }
}

public class CreateProductRequest
{
    [Required, MaxLength(160)] public string Name { get; init; } = string.Empty;
    [MaxLength(2000)] public string? Description { get; init; }
    [MaxLength(2000)] public string? Ingredients { get; init; }
    [MaxLength(80)] public string? Sku { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal Price { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? RegularPrice { get; init; }
    [RegularExpression("^[A-Z]{3}$")] public string Currency { get; init; } = "MXN";
    public Guid? CategoryId { get; init; }
    public int SortOrder { get; init; }
}

public sealed class UpdateProductRequest : CreateProductRequest
{
    public bool SyncPriceToCatalogs { get; init; } = false;
}

public sealed class LinkCatalogProductRequest
{
    [Required] public Guid ProductId { get; init; }
    public Guid? CategoryId { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? PriceOverride { get; init; }
    [Range(typeof(decimal), "0", "999999999999999")] public decimal? RegularPrice { get; init; }
    public int SortOrder { get; init; }
}

public sealed record CatalogProductLinkInfo(
    Guid CatalogId,
    string CatalogName,
    Guid? CategoryId,
    decimal EffectivePrice,
    decimal? PriceOverride);

public sealed record MasterProductSummary(
    Guid Id,
    string Name,
    string? Description,
    string? Ingredients,
    string? Sku,
    decimal BasePrice,
    string Currency,
    string Status,
    IReadOnlyList<Guid> ImageIds,
    IReadOnlyList<CatalogProductLinkInfo> Catalogs,
    decimal? QuantityOnHand = null,
    decimal? QuantityReserved = null,
    decimal? QuantityAvailable = null,
    string? UnitCode = null);

public sealed record MasterProductListResponse(
    int ActiveCount,
    int Limit,
    int? Remaining,
    IReadOnlyList<MasterProductSummary> Items);

public sealed record NextSkuSummary(string Sku);
public sealed record CatalogUsageSummary(
    string PlanName,
    int CatalogsUsed,
    int CatalogLimit,
    int? CatalogsRemaining,
    int CategoriesUsed,
    int CategoryLimit,
    int? CategoriesRemaining,
    int ProductsTotal,
    int ProductsActive,
    int ProductsArchived,
    int ProductLimit,
    int? ProductsRemaining);
public sealed record CatalogSummary(Guid Id, string Name, string Slug, string? Description, string Status, DateTime? PublishedAtUtc);
public sealed record CategorySummary(Guid Id, string Name, int SortOrder, bool IsActive);
public sealed record ProductSummary(Guid Id, string Name, string? Description, string? Ingredients, string? Sku, decimal Price, string Currency, string Status, Guid? CategoryId, IReadOnlyList<Guid> ImageIds, bool IsReadOnly = false, decimal? RegularPrice = null);
public sealed record PublicProductSummary(Guid Id, string Name, string? Description, string? Ingredients, decimal Price, string Currency, Guid? CategoryId, IReadOnlyList<Guid> ImageIds, decimal? RegularPrice = null);
public sealed record PublicCatalogDesign(string BrandName, string ThemeCode, string FontCode, string PrimaryColor, string AccentColor, Guid? LogoId, string BackgroundCode);
public sealed record PublicActiveCatalogLink(string Name, string Slug, string? Description);
public sealed record PublicDeliveryTariffConfig(
    bool IncludeDeliveryFeeInOrders,
    bool AutoCalculateDeliveryFee,
    decimal? DeliveryBaseFee,
    decimal? DeliveryFeePerKm,
    decimal? BusinessLatitude,
    decimal? BusinessLongitude,
    bool AllowDelivery = true,
    bool AllowPickup = true,
    bool AllowDineIn = true);
public sealed record PublicCatalog(string BusinessName, string CatalogName, string Slug, IReadOnlyList<CategorySummary> Categories, IReadOnlyList<PublicProductSummary> Products, PublicCatalogDesign? Design = null, bool OrdersEnabled = false, string? WhatsAppNumber = null, bool CanPrintPdf = false, string? BusinessDescription = null, string? FacebookUrl = null, string? InstagramUrl = null, string? TwitterUrl = null, bool IsActive = true, IReadOnlyList<PublicActiveCatalogLink>? AlternativeCatalogs = null, PublicOperatingStatus? OperatingStatus = null, PublicDeliveryTariffConfig? DeliveryTariff = null);

public interface ICatalogService
{
    Task<IReadOnlyList<CatalogSummary>> GetCatalogsAsync(CancellationToken ct);
    Task<CatalogUsageSummary> GetUsageSummaryAsync(CancellationToken ct);
    Task<CatalogSummary> CreateCatalogAsync(CreateCatalogRequest request, CancellationToken ct);
    Task<CatalogSummary> UpdateCatalogAsync(Guid id, UpdateCatalogRequest request, CancellationToken ct);
    Task<CatalogSummary> PublishCatalogAsync(Guid id, CancellationToken ct);
    Task<CatalogSummary> UnpublishCatalogAsync(Guid id, CancellationToken ct);
    Task ArchiveCatalogAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(Guid catalogId, CancellationToken ct);
    Task<CategorySummary> CreateCategoryAsync(Guid catalogId, CreateCategoryRequest request, CancellationToken ct);
    Task<CategorySummary> UpdateCategoryAsync(Guid catalogId, Guid categoryId, CreateCategoryRequest request, CancellationToken ct);
    Task DeactivateCategoryAsync(Guid catalogId, Guid categoryId, CancellationToken ct);
    Task<IReadOnlyList<ProductSummary>> GetProductsAsync(Guid catalogId, CancellationToken ct);
    Task<NextSkuSummary> GetNextSkuAsync(CancellationToken ct);
    Task<ProductSummary> CreateProductAsync(Guid catalogId, CreateProductRequest request, CancellationToken ct);
    Task<ProductSummary> UpdateProductAsync(Guid catalogId, Guid productId, UpdateProductRequest request, CancellationToken ct);
    Task ArchiveProductAsync(Guid catalogId, Guid productId, CancellationToken ct);
    Task<MasterProductListResponse> GetMasterProductsAsync(CancellationToken ct);
    Task<MasterProductSummary> CreateMasterProductAsync(CreateProductRequest request, CancellationToken ct);
    Task<MasterProductSummary> UpdateMasterProductAsync(Guid productId, UpdateProductRequest request, CancellationToken ct);
    Task ArchiveMasterProductAsync(Guid productId, CancellationToken ct);
    Task<ProductSummary> LinkProductToCatalogAsync(Guid catalogId, LinkCatalogProductRequest request, CancellationToken ct);
    Task UnlinkProductFromCatalogAsync(Guid catalogId, Guid productId, CancellationToken ct);
    Task<PublicCatalog> GetPublicCatalogAsync(string slug, CancellationToken ct);
}

