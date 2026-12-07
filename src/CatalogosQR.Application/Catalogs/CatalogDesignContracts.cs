using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Catalogs;

public sealed class UpdateCatalogDesignRequest
{
    [Required, RegularExpression("^(classic|botanical|modern|showcase|compact)$")] public string ThemeCode { get; init; } = "classic";
    [Required, RegularExpression("^(sans|serif|rounded|script|luxury|chic|warm)$")] public string FontCode { get; init; } = "sans";
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")] public string PrimaryColor { get; init; } = "#118477";
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")] public string AccentColor { get; init; } = "#f0b36a";
    [MaxLength(160)] public string? BrandName { get; init; }
    [RegularExpression("^(none|frame-wood|frame-chalkboard|frame-gold|frame-vintage|frame-minimalist|frame-terracotta|frame-trattoria|frame-espresso|frame-steakhouse|frame-noir-gold|frame-street-pop|frame-fresh-botanical|frame-sushi-zen|frame-patisserie|frame-cantina-fest|wood-light|wood-dark|marble-white|marble-dark|chalkboard|kraft|parchment|linen|concrete|tile|terrazzo|coffee-beans|ground-coffee|cocoa|wheat|spices|herbs|tomato-basil|citrus|mexican-textile|plate-watermark|coffee-cup-watermark|cake-watermark|burger-watermark|tacos-watermark|hotdog-watermark|pizza-watermark|cupcake-watermark|donut-watermark|fries-watermark|nails-art|beauty-cosmetics|spa-wellness|salon-hair|rose-gold|spring-blossom|spring-meadow|spring-pastel|summer-tropical|summer-ocean|summer-sunset|autumn-leaves|autumn-harvest|autumn-woodland|winter-snowflakes|winter-pine|winter-festive)$")]
    public string? BackgroundCode { get; init; }
}

public sealed record CatalogDesignDetails(Guid CatalogId, bool IsCustomizationEnabled, bool CanManage, string ThemeCode, string FontCode, string PrimaryColor, string AccentColor, string? BrandName, Guid? LogoId, string BackgroundCode);
public sealed record CatalogLogoUpload(Guid Id, string Url, string ContentType, long SizeBytes);

public interface ICatalogDesignService
{
    Task<CatalogDesignDetails> GetAsync(Guid catalogId, CancellationToken ct);
    Task<CatalogDesignDetails> UpdateAsync(Guid catalogId, UpdateCatalogDesignRequest request, CancellationToken ct);
    Task<CatalogLogoUpload> UploadLogoAsync(Guid catalogId, byte[] bytes, string contentType, CancellationToken ct);
    Task<(Stream Stream, string ContentType)> OpenLogoAsync(Guid logoId, CancellationToken ct);
    Task<PublicCatalogDesign?> GetPublicAsync(Guid catalogId, Guid tenantId, string businessName, CancellationToken ct);
}
