using CatalogosQR.Application.Catalogs;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Domain.Catalog;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Catalogs;

public sealed class CatalogMediaService(CatalogosQrDbContext db, ITenantContext tenantContext, IImageStorage storage, IEntitlementService entitlements) : ICatalogMediaService
{
    private const int MaximumImageBytes = 5 * 1024 * 1024;

    public async Task SetPrimaryProductImageAsync(Guid productId, Guid imageId, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(product.CatalogId, productId, ct)) throw new BusinessRuleException("El producto no se puede editar con el límite vigente.");
        var image = await db.ProductImages.SingleOrDefaultAsync(x => x.Id == imageId && x.ProductId == productId, ct) ?? throw new KeyNotFoundException("Imagen no encontrada.");
        var productImages = await db.ProductImages.Where(x => x.ProductId == productId).ToListAsync(ct);
        foreach (var productImage in productImages) productImage.IsPrimary = productImage.Id == imageId;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteProductImageAsync(Guid productId, Guid imageId, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(product.CatalogId, productId, ct))
            throw new BusinessRuleException("No se pueden eliminar imágenes de un producto que excede el límite vigente del plan gratuito.");

        var image = await db.ProductImages.SingleOrDefaultAsync(x => x.Id == imageId && x.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("Imagen no encontrada.");

        var totalImages = await db.ProductImages.CountAsync(x => x.ProductId == productId, ct);
        if (totalImages <= 1)
            throw new BusinessRuleException("El producto debe conservar al menos una imagen. Sube otra imagen primero si deseas reemplazarla.");

        var wasPrimary = image.IsPrimary;
        db.ProductImages.Remove(image);

        if (wasPrimary)
        {
            var nextPrimary = await db.ProductImages
                .Where(x => x.ProductId == productId && x.Id != imageId)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync(ct);
            if (nextPrimary is not null)
                nextPrimary.IsPrimary = true;
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<ImageUploadResult> AddProductImageAsync(Guid productId, byte[] bytes, string contentType, string? altText, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        if (bytes.Length is 0 or > MaximumImageBytes) throw new BusinessRuleException("La imagen debe medir entre 1 byte y 5 MB.");
        var extension = ValidateImage(bytes, contentType);
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(product.CatalogId, productId, ct))
            throw new BusinessRuleException("No se pueden agregar imágenes a un producto que excede el límite vigente del plan gratuito.");
        if (await db.ProductImages.CountAsync(x => x.ProductId == productId, ct) >= 3)
            throw new BusinessRuleException("Cada producto puede tener hasta 3 imágenes activas.");
        var key = await storage.SaveAsync(tenantId, bytes, extension, ct);
        var image = new ProductImage { TenantId = tenantId, ProductId = product.Id, StorageKey = key, ContentType = contentType, SizeBytes = bytes.Length, AltText = string.IsNullOrWhiteSpace(altText) ? null : altText.Trim()[..Math.Min(altText.Trim().Length, 250)], IsPrimary = !await db.ProductImages.AnyAsync(x => x.ProductId == productId, ct) };
        db.ProductImages.Add(image);
        await db.SaveChangesAsync(ct);
        return new ImageUploadResult(image.Id, $"/api/catalogs/images/{image.Id}", image.ContentType, image.SizeBytes);
    }

    public async Task<(Stream Stream, string ContentType)> OpenImageAsync(Guid imageId, CancellationToken ct)
    {
        var image = await db.ProductImages.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == imageId, ct) ?? throw new KeyNotFoundException("Imagen no encontrada.");
        var product = await db.Products.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == image.ProductId && x.TenantId == image.TenantId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        var catalogIsPublic = await db.Catalogs.IgnoreQueryFilters().AnyAsync(x => x.Id == product.CatalogId && x.TenantId == image.TenantId && x.Status == CatalogStatus.Published, ct);
        if (!catalogIsPublic && tenantContext.TenantId != image.TenantId) throw new KeyNotFoundException("Imagen no encontrada.");
        return (await storage.OpenReadAsync(image.StorageKey, ct), image.ContentType);
    }

    private static string ValidateImage(byte[] bytes, string contentType)
    {
        if (contentType == "image/jpeg" && bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
        if (contentType == "image/png" && bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (contentType == "image/webp" && bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        throw new BusinessRuleException("Solo se admiten imágenes JPEG, PNG y WebP con contenido válido.");
    }
}
