using System.Data;
using CatalogosQR.Application.Catalogs;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Domain.Catalog;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Catalogs;

public sealed class CatalogService(CatalogosQrDbContext db, ITenantContext tenantContext, IEntitlementService entitlements, ICatalogDesignService designs) : ICatalogService
{
    private Guid TenantId => tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<IReadOnlyList<CatalogSummary>> GetCatalogsAsync(CancellationToken ct) =>
        await db.Catalogs.AsNoTracking().OrderBy(x => x.CreatedAtUtc).Select(x => ToSummary(x)).ToListAsync(ct);

    public async Task<CatalogSummary> CreateCatalogAsync(CreateCatalogRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var count = await db.Catalogs.CountAsync(x => x.Status != CatalogStatus.Archived, ct);
        EnsureBelowLimit(count, await entitlements.GetLimitAsync("catalogs.max", ct), "Se alcanzó el límite de catálogos del plan.");
        var slug = NormalizeSlug(request.Slug);
        if (await db.Catalogs.AnyAsync(x => x.Slug == slug, ct)) throw new BusinessRuleException("El identificador público ya está en uso.");
        var entity = new Domain.Catalog.Catalog { TenantId = TenantId, Name = request.Name.Trim(), Slug = slug, Description = request.Description?.Trim(), Status = CatalogStatus.Draft };
        db.Catalogs.Add(entity);
        db.QrConfigurations.Add(new QrConfiguration { TenantId = entity.TenantId, CatalogId = entity.Id, WatermarkEnabled = true, WatermarkText = "CatálogosQR", IsActive = true });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToSummary(entity);
    }

    public async Task<CatalogSummary> UpdateCatalogAsync(Guid id, UpdateCatalogRequest request, CancellationToken ct)
    {
        var entity = await GetCatalogAsync(id, ct);
        entity.Name = request.Name.Trim(); entity.Description = request.Description?.Trim(); entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToSummary(entity);
    }

    public async Task<CatalogSummary> PublishCatalogAsync(Guid id, CancellationToken ct)
    {
        var entity = await GetCatalogAsync(id, ct);
        entity.Status = CatalogStatus.Published; entity.PublishedAtUtc = DateTime.UtcNow; entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToSummary(entity);
    }

    public async Task ArchiveCatalogAsync(Guid id, CancellationToken ct)
    {
        var entity = await GetCatalogAsync(id, ct);
        entity.Status = CatalogStatus.Archived; entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(Guid catalogId, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        return await db.Categories.AsNoTracking().Where(x => x.CatalogId == catalogId).OrderBy(x => x.SortOrder).Select(x => new CategorySummary(x.Id, x.Name, x.SortOrder, x.IsActive)).ToListAsync(ct);
    }

    public async Task<CategorySummary> CreateCategoryAsync(Guid catalogId, CreateCategoryRequest request, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var count = await db.Categories.CountAsync(x => x.CatalogId == catalogId && x.IsActive, ct);
        EnsureBelowLimit(count, await entitlements.GetLimitAsync("categories.per_catalog.max", ct), "Se alcanzó el límite de categorías del plan.");
        var entity = new Category { TenantId = TenantId, CatalogId = catalogId, Name = request.Name.Trim(), SortOrder = request.SortOrder };
        db.Categories.Add(entity);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new CategorySummary(entity.Id, entity.Name, entity.SortOrder, entity.IsActive);
    }

    public async Task<CategorySummary> UpdateCategoryAsync(Guid catalogId, Guid categoryId, CreateCategoryRequest request, CancellationToken ct)
    {
        var entity = await db.Categories.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.Id == categoryId, ct) ?? throw new KeyNotFoundException("Categoría no encontrada.");
        entity.Name = request.Name.Trim(); entity.SortOrder = request.SortOrder; entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return new CategorySummary(entity.Id, entity.Name, entity.SortOrder, entity.IsActive);
    }

    public async Task DeactivateCategoryAsync(Guid catalogId, Guid categoryId, CancellationToken ct)
    {
        var entity = await db.Categories.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.Id == categoryId, ct) ?? throw new KeyNotFoundException("Categoría no encontrada.");
        entity.IsActive = false; entity.UpdatedAtUtc = DateTime.UtcNow;
        var products = await db.Products.Where(x => x.CategoryId == categoryId).ToListAsync(ct);
        foreach (var product in products) product.CategoryId = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProductSummary>> GetProductsAsync(Guid catalogId, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        var products = await db.Products.AsNoTracking().Where(x => x.CatalogId == catalogId && x.Status != ProductStatus.Archived).OrderBy(x => x.SortOrder).ToListAsync(ct);
        return await MapProductsAsync(products, ct, markReadOnlyProducts: true);
    }

    public async Task<ProductSummary> CreateProductAsync(Guid catalogId, CreateProductRequest request, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var count = await db.Products.CountAsync(x => x.CatalogId == catalogId && x.Status != ProductStatus.Archived, ct);
        EnsureBelowLimit(count, await entitlements.GetLimitAsync("products.per_catalog.max", ct), "Se alcanzó el límite de productos del plan.");
        var entity = new Product { TenantId = TenantId, CatalogId = catalogId, CategoryId = request.CategoryId, Name = request.Name.Trim(), Description = request.Description?.Trim(), Ingredients = request.Ingredients?.Trim(), Sku = request.Sku?.Trim(), Price = request.Price, Currency = request.Currency, SortOrder = request.SortOrder, Status = ProductStatus.Active };
        db.Products.Add(entity); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return (await MapProductsAsync([entity], ct)).Single();
    }

    public async Task<ProductSummary> UpdateProductAsync(Guid catalogId, Guid productId, UpdateProductRequest request, CancellationToken ct)
    {
        var entity = await db.Products.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.Id == productId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(catalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede editarse mientras exceda el límite vigente del plan gratuito. Reactiva Premium o ajusta el catálogo dentro del límite.");
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        entity.CategoryId = request.CategoryId; entity.Name = request.Name.Trim(); entity.Description = request.Description?.Trim(); entity.Ingredients = request.Ingredients?.Trim(); entity.Sku = request.Sku?.Trim(); entity.Price = request.Price; entity.Currency = request.Currency; entity.SortOrder = request.SortOrder; entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await MapProductsAsync([entity], ct)).Single();
    }

    public async Task ArchiveProductAsync(Guid catalogId, Guid productId, CancellationToken ct)
    {
        var entity = await db.Products.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.Id == productId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(catalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede archivarse mientras exceda el límite vigente del plan gratuito.");
        entity.Status = ProductStatus.Archived; entity.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<PublicCatalog> GetPublicCatalogAsync(string slug, CancellationToken ct)
    {
        var catalog = await db.Catalogs.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.Status == CatalogStatus.Published && c.Slug == slug)
            .Join(db.Businesses.IgnoreQueryFilters().AsNoTracking(), c => c.TenantId, b => b.TenantId, (c, b) => new { Catalog = c, Business = b })
            .SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Catálogo público no encontrado.");
        var categories = await db.Categories.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == catalog.Catalog.TenantId && x.CatalogId == catalog.Catalog.Id && x.IsActive).OrderBy(x => x.SortOrder).Select(x => new CategorySummary(x.Id, x.Name, x.SortOrder, x.IsActive)).ToListAsync(ct);
        var products = await db.Products.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == catalog.Catalog.TenantId && x.CatalogId == catalog.Catalog.Id && x.Status == ProductStatus.Active).OrderBy(x => x.SortOrder).ToListAsync(ct);
        var publicProducts = (await MapProductsAsync(products, ct, ignoreFilters: true))
            .Select(x => new PublicProductSummary(x.Id, x.Name, x.Description, x.Ingredients, x.Price, x.Currency, x.CategoryId, x.ImageIds)).ToArray();
        var design = await designs.GetPublicAsync(catalog.Catalog.Id, catalog.Catalog.TenantId, catalog.Business.Name, ct);
        var ordersEnabled = await entitlements.HasActiveModuleAsync(catalog.Catalog.TenantId, "ORDERS", ct);
        var canPrintPdf = (await entitlements.GetPremiumAccessStateAsync(catalog.Catalog.TenantId, ct)).HasAccess ||
            await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                   join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                   where subscription.TenantId == catalog.Catalog.TenantId && subscription.Status == SubscriptionStatus.Expired && !plan.IsFree
                   select subscription.Id).AnyAsync(ct);
        return new PublicCatalog(catalog.Business.Name, catalog.Catalog.Name, catalog.Catalog.Slug, categories, publicProducts, design,
            ordersEnabled, ordersEnabled ? catalog.Business.WhatsAppNumber : null, canPrintPdf);
    }

    private async Task<IReadOnlyList<ProductSummary>> MapProductsAsync(IReadOnlyList<Product> products, CancellationToken ct, bool ignoreFilters = false, bool markReadOnlyProducts = false)
    {
        var ids = products.Select(x => x.Id).ToArray();
        var imageQuery = db.ProductImages.AsNoTracking().Where(x => ids.Contains(x.ProductId));
        if (ignoreFilters) imageQuery = imageQuery.IgnoreQueryFilters();
        var imageRows = await imageQuery.ToListAsync(ct);
        var images = imageRows.GroupBy(x => x.ProductId).ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).ThenBy(i => i.CreatedAtUtc).Select(i => i.Id).ToArray());
        var readOnlyIds = new HashSet<Guid>();
        if (markReadOnlyProducts)
        {
            var limit = await entitlements.GetLimitAsync("products.per_catalog.max", ct);
            if (limit >= 0)
                foreach (var product in products.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).Skip(limit))
                    readOnlyIds.Add(product.Id);
        }
        return products.Select(x => new ProductSummary(x.Id, x.Name, x.Description, x.Ingredients, x.Sku, x.Price, x.Currency, x.Status.ToString(), x.CategoryId, images.GetValueOrDefault(x.Id, Array.Empty<Guid>()), readOnlyIds.Contains(x.Id))).ToArray();
    }

    private async Task<Domain.Catalog.Catalog> GetCatalogAsync(Guid id, CancellationToken ct) =>
        await db.Catalogs.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException("Catálogo no encontrado.");

    private async Task ValidateCategoryAsync(Guid catalogId, Guid? categoryId, CancellationToken ct)
    {
        if (categoryId is null) return;
        if (!await db.Categories.AnyAsync(x => x.Id == categoryId && x.CatalogId == catalogId && x.IsActive, ct))
            throw new BusinessRuleException("La categoría no pertenece a este catálogo o está desactivada.");
    }

    private static void EnsureBelowLimit(int count, int limit, string message)
    {
        if (limit >= 0 && count >= limit) throw new BusinessRuleException(message);
    }

    private static string NormalizeSlug(string value)
    {
        var slug = value.Trim().ToLowerInvariant();
        if (slug.Length is < 3 or > 100 || slug.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '-')) || slug.StartsWith('-') || slug.EndsWith('-'))
            throw new BusinessRuleException("El slug debe tener entre 3 y 100 caracteres, con letras ASCII, números y guiones internos.");
        return slug;
    }

    private static CatalogSummary ToSummary(Domain.Catalog.Catalog x) => new(x.Id, x.Name, x.Slug, x.Description, x.Status.ToString(), x.PublishedAtUtc);
}
