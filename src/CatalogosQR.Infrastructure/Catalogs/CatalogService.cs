using System.Data;
using CatalogosQR.Application.Business;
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

public sealed class CatalogService(CatalogosQrDbContext db, ITenantContext tenantContext, IEntitlementService entitlements, ICatalogDesignService designs, IBusinessScheduleService businessSchedule) : ICatalogService
{
    private Guid TenantId => tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<IReadOnlyList<CatalogSummary>> GetCatalogsAsync(CancellationToken ct) =>
        await db.Catalogs.AsNoTracking().OrderBy(x => x.CreatedAtUtc).Select(x => ToSummary(x)).ToListAsync(ct);

    public async Task<CatalogUsageSummary> GetUsageSummaryAsync(CancellationToken ct)
    {
        var tenantId = TenantId;
        var premiumState = await entitlements.GetPremiumAccessStateAsync(tenantId, ct);
        var now = DateTime.UtcNow;

        SubscriptionPlan? plan = null;
        if (premiumState.HasAccess)
        {
            var activeSub = await db.Subscriptions.AsNoTracking()
                .Where(x => x.Status == SubscriptionStatus.Active && x.PlanCode != "FREE")
                .OrderByDescending(x => x.StartedAtUtc)
                .ThenByDescending(x => x.CreatedAtUtc)
                .Select(x => new { x.SubscriptionPlanId, x.PendingPlanId, x.PendingStartsAtUtc })
                .FirstOrDefaultAsync(ct);
            var planId = activeSub?.PendingPlanId.HasValue == true && activeSub.PendingStartsAtUtc <= now
                ? activeSub.PendingPlanId
                : activeSub?.SubscriptionPlanId;
            if (planId.HasValue)
                plan = await db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(x => x.Id == planId.Value, ct);
        }

        plan ??= await db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.Code == "FREE" && x.IsFree && x.IsPublished && x.EffectiveFromUtc <= now && (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > now))
            .OrderByDescending(x => x.Version)
            .FirstAsync(ct);

        var catalogsUsed = await db.Catalogs.AsNoTracking().CountAsync(x => x.Status != CatalogStatus.Archived, ct);
        var categoriesUsed = await db.Categories.AsNoTracking().CountAsync(ct);
        var productsTotal = await db.Products.AsNoTracking().CountAsync(ct);
        var productsArchived = await db.Products.AsNoTracking().CountAsync(x => x.Status == ProductStatus.Archived, ct);
        var productsActive = productsTotal - productsArchived;

        int? catalogsRemaining = plan.CatalogLimit < 0 ? null : Math.Max(0, plan.CatalogLimit - catalogsUsed);
        int? categoriesRemaining = plan.CategoryLimit < 0 ? null : Math.Max(0, plan.CategoryLimit - categoriesUsed);
        int? productsRemaining = plan.ProductLimit < 0 ? null : Math.Max(0, plan.ProductLimit - productsTotal);

        return new CatalogUsageSummary(
            plan.Name,
            catalogsUsed,
            plan.CatalogLimit,
            catalogsRemaining,
            categoriesUsed,
            plan.CategoryLimit,
            categoriesRemaining,
            productsTotal,
            productsActive,
            productsArchived,
            plan.ProductLimit,
            productsRemaining);
    }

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

    public async Task<CatalogSummary> UnpublishCatalogAsync(Guid id, CancellationToken ct)
    {
        var entity = await GetCatalogAsync(id, ct);
        if (entity.Status == CatalogStatus.Archived)
            throw new BusinessRuleException("No se puede desactivar un catálogo archivado.");
        entity.Status = CatalogStatus.Draft; entity.UpdatedAtUtc = DateTime.UtcNow;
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

    public async Task<NextSkuSummary> GetNextSkuAsync(CancellationToken ct)
    {
        return new NextSkuSummary(await GenerateNextSkuAsync(ct));
    }

    public async Task<ProductSummary> CreateProductAsync(Guid catalogId, CreateProductRequest request, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var count = await db.Products.CountAsync(x => x.CatalogId == catalogId && x.Status != ProductStatus.Archived, ct);
        EnsureBelowLimit(count, await entitlements.GetLimitAsync("products.per_catalog.max", ct), "Se alcanzó el límite de productos del plan.");
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? await GenerateNextSkuAsync(ct) : request.Sku.Trim();
        await EnsureUniqueSkuAsync(sku, null, ct);
        var entity = new Product { TenantId = TenantId, CatalogId = catalogId, CategoryId = request.CategoryId, Name = request.Name.Trim(), Description = request.Description?.Trim(), Ingredients = request.Ingredients?.Trim(), Sku = sku, Price = request.Price, Currency = request.Currency, SortOrder = request.SortOrder, Status = ProductStatus.Active };
        db.Products.Add(entity); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return (await MapProductsAsync([entity], ct)).Single();
    }

    public async Task<ProductSummary> UpdateProductAsync(Guid catalogId, Guid productId, UpdateProductRequest request, CancellationToken ct)
    {
        var entity = await db.Products.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.Id == productId, ct) ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(catalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede editarse mientras exceda el límite vigente del plan gratuito. Reactiva Premium o ajusta el catálogo dentro del límite.");
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
        if (sku is not null)
            await EnsureUniqueSkuAsync(sku, productId, ct);
        entity.CategoryId = request.CategoryId; entity.Name = request.Name.Trim(); entity.Description = request.Description?.Trim(); entity.Ingredients = request.Ingredients?.Trim(); entity.Sku = sku; entity.Price = request.Price; entity.Currency = request.Currency; entity.SortOrder = request.SortOrder; entity.UpdatedAtUtc = DateTime.UtcNow;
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
            .Where(c => c.Slug == slug)
            .Join(db.Businesses.IgnoreQueryFilters().AsNoTracking(), c => c.TenantId, b => b.TenantId, (c, b) => new { Catalog = c, Business = b })
            .SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException("Catálogo público no encontrado.");

        if (catalog.Catalog.Status != CatalogStatus.Published)
        {
            var fallbackDesign = await designs.GetPublicAsync(catalog.Catalog.Id, catalog.Catalog.TenantId, catalog.Business.Name, ct);
            var alternatives = await db.Catalogs.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.TenantId == catalog.Catalog.TenantId && c.Status == CatalogStatus.Published && c.Id != catalog.Catalog.Id)
                .OrderBy(c => c.CreatedAtUtc)
                .Select(c => new PublicActiveCatalogLink(c.Name, c.Slug, c.Description))
                .ToListAsync(ct);

            return new PublicCatalog(
                catalog.Business.Name, catalog.Catalog.Name, catalog.Catalog.Slug,
                [], [], fallbackDesign, false, catalog.Business.WhatsAppNumber, false,
                catalog.Business.Description, catalog.Business.FacebookUrl, catalog.Business.InstagramUrl, catalog.Business.TwitterUrl,
                IsActive: false, AlternativeCatalogs: alternatives);
        }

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
        var operatingStatus = await businessSchedule.GetPublicOperatingStatusAsync(catalog.Catalog.TenantId, ct);
        return new PublicCatalog(catalog.Business.Name, catalog.Catalog.Name, catalog.Catalog.Slug, categories, publicProducts, design,
            ordersEnabled, catalog.Business.WhatsAppNumber, canPrintPdf, catalog.Business.Description, catalog.Business.FacebookUrl, catalog.Business.InstagramUrl, catalog.Business.TwitterUrl,
            IsActive: true, AlternativeCatalogs: [], OperatingStatus: operatingStatus);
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

    private async Task<string> GenerateNextSkuAsync(CancellationToken ct)
    {
        var existingSkus = await db.Products.AsNoTracking()
            .Where(x => x.Sku != null)
            .Select(x => x.Sku!)
            .ToListAsync(ct);

        var maxNum = 0;
        foreach (var existing in existingSkus)
        {
            if (existing.StartsWith("PROD-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(existing.AsSpan(5), out var num) &&
                num > maxNum)
            {
                maxNum = num;
            }
        }

        var next = maxNum + 1;
        while (existingSkus.Any(s => string.Equals(s, $"PROD-{next:D8}", StringComparison.OrdinalIgnoreCase)))
        {
            next++;
        }

        return $"PROD-{next:D8}";
    }

    private async Task EnsureUniqueSkuAsync(string sku, Guid? excludeProductId, CancellationToken ct)
    {
        var normalized = sku.Trim().ToUpperInvariant();
        var exists = await db.Products.AsNoTracking()
            .AnyAsync(x => (!excludeProductId.HasValue || x.Id != excludeProductId.Value)
                && x.Sku != null && x.Sku.ToUpper() == normalized, ct);
        if (exists)
            throw new BusinessRuleException($"Ya existe un producto con el SKU '{sku}' en este negocio.");
    }

    private static CatalogSummary ToSummary(Domain.Catalog.Catalog x) => new(x.Id, x.Name, x.Slug, x.Description, x.Status.ToString(), x.PublishedAtUtc);
}
