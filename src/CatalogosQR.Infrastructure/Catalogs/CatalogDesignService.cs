using CatalogosQR.Application.Catalogs;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Domain.Catalog;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Catalogs;

public sealed class CatalogDesignService(CatalogosQrDbContext db, ITenantContext tenantContext, IEntitlementService entitlements, IImageStorage storage) : ICatalogDesignService
{
    private const int MaximumLogoBytes = 5 * 1024 * 1024;
    private Guid TenantId => tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<CatalogDesignDetails> GetAsync(Guid catalogId, CancellationToken ct)
    {
        var catalog = await FindCatalogAsync(catalogId, ct);
        var premium = await entitlements.HasActivePremiumAsync(catalog.TenantId, ct);

        var design = await db.CatalogDesigns.AsNoTracking().SingleOrDefaultAsync(x => x.CatalogId == catalogId, ct);
        return ToDetails(catalogId, premium, tenantContext.CanManageCatalogDesign, design);
    }

    public async Task<CatalogDesignDetails> UpdateAsync(Guid catalogId, UpdateCatalogDesignRequest request, CancellationToken ct)
    {
        EnsureCanManage();

        var catalog = await FindCatalogAsync(catalogId, ct);
        await EnsurePremium(catalog.TenantId, ct);
        
        var design = await GetOrCreateAsync(catalogId, ct);
        design.ThemeCode = request.ThemeCode;
        design.FontCode = request.FontCode;
        design.PrimaryColor = request.PrimaryColor.ToUpperInvariant();
        design.AccentColor = request.AccentColor.ToUpperInvariant();
        design.BrandName = string.IsNullOrWhiteSpace(request.BrandName) ? null : request.BrandName.Trim();

        if (request.BackgroundCode is not null) 
            design.BackgroundCode = request.BackgroundCode;

        design.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return ToDetails(catalogId, true, true, design);
    }

    public async Task<CatalogLogoUpload> UploadLogoAsync(Guid catalogId, byte[] bytes, string contentType, CancellationToken ct)
    {
        EnsureCanManage();
        var catalog = await FindCatalogAsync(catalogId, ct);
        await EnsurePremium(catalog.TenantId, ct);
        if (bytes.Length is 0 or > MaximumLogoBytes) throw new BusinessRuleException("El logo debe medir entre 1 byte y 5 MB.");
        var extension = ValidateImage(bytes, contentType);
        var key = await storage.SaveAsync(catalog.TenantId, bytes, extension, ct);
        var asset = new CatalogAsset { TenantId = catalog.TenantId, CatalogId = catalogId, AssetType = "Logo", StorageKey = key, ContentType = contentType, SizeBytes = bytes.Length };
        db.CatalogAssets.Add(asset);
        var design = await GetOrCreateAsync(catalogId, ct);
        design.LogoAssetId = asset.Id;
        design.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return new CatalogLogoUpload(asset.Id, $"/api/catalogs/design-assets/{asset.Id}", contentType, bytes.Length);
    }

    public async Task<(Stream Stream, string ContentType)> OpenLogoAsync(Guid logoId, CancellationToken ct)
    {
        var asset = await db.CatalogAssets.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == logoId && x.AssetType == "Logo" && x.ArchivedAtUtc == null, ct)
            ?? throw new KeyNotFoundException("Logo no encontrado.");
        var catalog = await db.Catalogs.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == asset.CatalogId && x.TenantId == asset.TenantId, ct)
            ?? throw new KeyNotFoundException("Catálogo no encontrado.");
        var publicAndPremium = catalog.Status == Domain.Shared.CatalogStatus.Published && await entitlements.HasActivePremiumAsync(asset.TenantId, ct);
        if (!publicAndPremium && tenantContext.TenantId != asset.TenantId) throw new KeyNotFoundException("Logo no encontrado.");
        if (!await entitlements.HasActivePremiumAsync(asset.TenantId, ct)) throw new KeyNotFoundException("Logo no encontrado.");
        return (await storage.OpenReadAsync(asset.StorageKey, ct), asset.ContentType);
    }

    public async Task<PublicCatalogDesign?> GetPublicAsync(Guid catalogId, Guid tenantId, string businessName, CancellationToken ct)
    {
        if (!await entitlements.HasActivePremiumAsync(tenantId, ct)) return null;
        var design = await db.CatalogDesigns.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.TenantId == tenantId, ct);
        var logoId = design?.LogoAssetId;
        if (logoId is not null && !await db.CatalogAssets.IgnoreQueryFilters().AnyAsync(x => x.Id == logoId && x.TenantId == tenantId && x.CatalogId == catalogId && x.ArchivedAtUtc == null, ct)) logoId = null;
        return new PublicCatalogDesign(
            string.IsNullOrWhiteSpace(design?.BrandName) ? businessName : design.BrandName!,
            design?.ThemeCode ?? "classic", design?.FontCode ?? "sans", design?.PrimaryColor ?? "#118477", design?.AccentColor ?? "#F0B36A",
            logoId, design?.BackgroundCode ?? "none");
    }

    private async Task<Domain.Catalog.Catalog> FindCatalogAsync(Guid catalogId, CancellationToken ct)
    {
    
         return  await db.Catalogs.SingleOrDefaultAsync(x => x.Id == catalogId, ct) ?? throw new KeyNotFoundException("Catálogo no encontrado.");

    }

    private async Task<CatalogDesign> GetOrCreateAsync(Guid catalogId, CancellationToken ct)
    {
        var design = await db.CatalogDesigns.SingleOrDefaultAsync(x => x.CatalogId == catalogId, ct);
        if (design is not null) return design;
        design = new CatalogDesign { TenantId = TenantId, CatalogId = catalogId };
        db.CatalogDesigns.Add(design);
        return design;
    }

    private async Task EnsurePremium(Guid tenantId, CancellationToken ct)
    {
        if (!await entitlements.HasActivePremiumAsync(tenantId, ct)) throw new BusinessRuleException("La personalización del catálogo digital está disponible con Premium activo.");
    }

    private void EnsureCanManage()
    {
        if (!tenantContext.CanManageCatalogDesign) throw new UnauthorizedAccessException("Solo el propietario administrador del negocio puede personalizar el catálogo.");
    }

    private static CatalogDesignDetails ToDetails(Guid id, bool premium, bool canManage, CatalogDesign? design) 
    {

     return
     new
     (
        id, premium, canManage, design?.ThemeCode ?? "classic", design?.FontCode ?? "sans", design?.PrimaryColor ?? "#118477", design?.AccentColor ?? "#F0B36A", design?.BrandName,
        design?.LogoAssetId, design?.BackgroundCode ?? "none"
    );

    }
    private static string ValidateImage(byte[] bytes, string contentType)
    {
        if (contentType == "image/jpeg" && bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
        if (contentType == "image/png" && bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (contentType == "image/webp" && bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        throw new BusinessRuleException("Solo se admiten imágenes JPEG, PNG y WebP con contenido válido.");
    }
}
