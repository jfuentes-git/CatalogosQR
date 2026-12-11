using System.Data;
using System.Globalization;
using System.Text;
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
        var links = await db.CatalogProducts.AsNoTracking()
            .Where(x => x.CatalogId == catalogId && x.IsVisible)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        if (links.Count > 0)
        {
            var linkedIds = links.Select(x => x.ProductId).ToArray();
            var productMap = await db.Products.AsNoTracking()
                .Where(x => linkedIds.Contains(x.Id) && x.Status != ProductStatus.Archived)
                .ToDictionaryAsync(x => x.Id, ct);
            var orderedProducts = links
                .Where(l => productMap.ContainsKey(l.ProductId))
                .Select(l =>
                {
                    var p = productMap[l.ProductId];
                    return new Product
                    {
                        Id = p.Id,
                        TenantId = p.TenantId,
                        CatalogId = catalogId,
                        CategoryId = l.CategoryId,
                        Name = p.Name,
                        Description = p.Description,
                        Ingredients = p.Ingredients,
                        Sku = p.Sku,
                        Price = l.PriceOverride ?? p.Price,
                        Currency = p.Currency,
                        Status = p.Status,
                        SortOrder = l.SortOrder,
                        CreatedAtUtc = p.CreatedAtUtc,
                        UpdatedAtUtc = p.UpdatedAtUtc
                    };
                }).ToList();
            var regularPrices = links.ToDictionary(l => l.ProductId, l => l.RegularPrice);
            return await MapProductsAsync(orderedProducts, ct, markReadOnlyProducts: true, regularPricesByProduct: regularPrices);
        }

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
        if (!request.CategoryId.HasValue)
            throw new BusinessRuleException("Debes seleccionar una categoría activa de este catálogo para guardar el producto.");
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var count = await db.Products.CountAsync(x => x.Status != ProductStatus.Archived, ct);
        EnsureBelowLimit(count, await entitlements.GetLimitAsync("products.per_catalog.max", ct), "Se alcanzó el límite de productos del plan.");
        await EnsureUniqueProductNameAsync(request.Name, null, fromCatalogEditor: true, ct);
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? await GenerateNextSkuAsync(ct) : request.Sku.Trim();
        await EnsureUniqueSkuAsync(sku, null, ct);
        var regularPrice = NormalizeAndValidateRegularPrice(request.RegularPrice, request.Price);
        var entity = new Product { TenantId = TenantId, CatalogId = catalogId, CategoryId = request.CategoryId, Name = request.Name.Trim(), Description = request.Description?.Trim(), Ingredients = request.Ingredients?.Trim(), Sku = sku, Price = request.Price, Currency = request.Currency, SortOrder = request.SortOrder, Status = ProductStatus.Active };
        db.Products.Add(entity);
        db.CatalogProducts.Add(new CatalogProduct
        {
            TenantId = TenantId,
            CatalogId = catalogId,
            ProductId = entity.Id,
            CategoryId = request.CategoryId,
            PriceOverride = null,
            RegularPrice = regularPrice,
            SortOrder = request.SortOrder,
            IsVisible = true
        });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return (await MapProductsAsync([entity], ct, regularPricesByProduct: new Dictionary<Guid, decimal?> { [entity.Id] = regularPrice })).Single();
    }

    public async Task<ProductSummary> UpdateProductAsync(Guid catalogId, Guid productId, UpdateProductRequest request, CancellationToken ct)
    {
        var link = await db.CatalogProducts.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.ProductId == productId, ct);
        var entity = await db.Products.SingleOrDefaultAsync(x => x.Id == productId && (x.CatalogId == catalogId || link != null), ct)
            ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(entity.CatalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede editarse mientras exceda el límite vigente del plan gratuito. Reactiva Premium o ajusta el catálogo dentro del límite.");
        if (!request.CategoryId.HasValue)
            throw new BusinessRuleException("Debes seleccionar una categoría activa de este catálogo para guardar el producto.");
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        await EnsureUniqueProductNameAsync(request.Name, productId, fromCatalogEditor: false, ct);
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
        if (sku is not null)
            await EnsureUniqueSkuAsync(sku, productId, ct);
        var regularPrice = NormalizeAndValidateRegularPrice(request.RegularPrice, request.Price);

        var linkCount = await db.CatalogProducts.CountAsync(x => x.ProductId == productId, ct);
        entity.Name = request.Name.Trim();
        entity.Description = request.Description?.Trim();
        entity.Ingredients = request.Ingredients?.Trim();
        entity.Sku = sku;
        entity.Currency = request.Currency;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        if (link is not null)
        {
            link.CategoryId = request.CategoryId;
            link.SortOrder = request.SortOrder;
            link.RegularPrice = regularPrice;
            link.UpdatedAtUtc = DateTime.UtcNow;
            if (linkCount > 1)
            {
                link.PriceOverride = request.Price;
            }
            else
            {
                entity.CategoryId = request.CategoryId;
                entity.Price = request.Price;
                entity.SortOrder = request.SortOrder;
                link.PriceOverride = null;
            }
        }
        else
        {
            entity.CategoryId = request.CategoryId;
            entity.Price = request.Price;
            entity.SortOrder = request.SortOrder;
        }

        await db.SaveChangesAsync(ct);
        var view = new Product
        {
            Id = entity.Id, TenantId = entity.TenantId, CatalogId = catalogId, CategoryId = request.CategoryId,
            Name = entity.Name, Description = entity.Description, Ingredients = entity.Ingredients, Sku = entity.Sku,
            Price = request.Price, Currency = entity.Currency, Status = entity.Status, SortOrder = request.SortOrder,
            CreatedAtUtc = entity.CreatedAtUtc, UpdatedAtUtc = entity.UpdatedAtUtc
        };
        return (await MapProductsAsync([view], ct, regularPricesByProduct: new Dictionary<Guid, decimal?> { [entity.Id] = link is not null ? regularPrice : null })).Single();
    }

    public async Task ArchiveProductAsync(Guid catalogId, Guid productId, CancellationToken ct)
    {
        var links = await db.CatalogProducts.Where(x => x.ProductId == productId).ToListAsync(ct);
        var currentLink = links.FirstOrDefault(x => x.CatalogId == catalogId);
        var entity = await db.Products.SingleOrDefaultAsync(x => x.Id == productId && (x.CatalogId == catalogId || currentLink != null), ct)
            ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(entity.CatalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede archivarse mientras exceda el límite vigente del plan gratuito.");

        if (links.Count > 1 && currentLink is not null)
        {
            // Solo desvincula del catálogo actual; conserva el producto maestro en los demás catálogos
            db.CatalogProducts.Remove(currentLink);
        }
        else
        {
            entity.Status = ProductStatus.Archived;
            entity.UpdatedAtUtc = DateTime.UtcNow;
            if (links.Count > 0) db.CatalogProducts.RemoveRange(links);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<MasterProductListResponse> GetMasterProductsAsync(CancellationToken ct)
    {
        var limit = await entitlements.GetLimitAsync("products.per_catalog.max", ct);
        var products = await db.Products.AsNoTracking()
            .Where(x => x.Status != ProductStatus.Archived)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

        var ids = products.Select(x => x.Id).ToArray();
        var images = ids.Length == 0
            ? new Dictionary<Guid, IReadOnlyList<Guid>>()
            : (await db.ProductImages.AsNoTracking().Where(x => ids.Contains(x.ProductId)).ToListAsync(ct))
                .GroupBy(x => x.ProductId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).ThenBy(i => i.CreatedAtUtc).Select(i => i.Id).ToArray());

        var links = ids.Length == 0
            ? new Dictionary<Guid, IReadOnlyList<CatalogProductLinkInfo>>()
            : (await (from cp in db.CatalogProducts.AsNoTracking()
                      join c in db.Catalogs.AsNoTracking() on new { cp.TenantId, Id = cp.CatalogId } equals new { c.TenantId, c.Id }
                      join p in db.Products.AsNoTracking() on new { cp.TenantId, Id = cp.ProductId } equals new { p.TenantId, p.Id }
                      where ids.Contains(cp.ProductId) && c.Status != CatalogStatus.Archived && cp.IsVisible
                      select new { cp.ProductId, cp.CatalogId, CatalogName = c.Name, cp.CategoryId, EffectivePrice = cp.PriceOverride ?? p.Price, cp.PriceOverride })
                      .ToListAsync(ct))
                .GroupBy(x => x.ProductId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<CatalogProductLinkInfo>)g
                    .Select(x => new CatalogProductLinkInfo(x.CatalogId, x.CatalogName, x.CategoryId, x.EffectivePrice, x.PriceOverride))
                    .OrderBy(x => x.CatalogName).ToArray());

        var inventoryByProduct = ids.Length == 0
            ? new Dictionary<Guid, InventoryItem>()
            : await db.InventoryItems.AsNoTracking()
                .Where(x => ids.Contains(x.ProductId) && x.IsActive)
                .ToDictionaryAsync(x => x.ProductId, ct);

        var items = products.Select(p =>
        {
            inventoryByProduct.TryGetValue(p.Id, out var inv);
            var available = inv is null ? (decimal?)null : Math.Max(0m, inv.QuantityOnHand - inv.QuantityReserved);
            return new MasterProductSummary(
                p.Id, p.Name, p.Description, p.Ingredients, p.Sku, p.Price, p.Currency, p.Status.ToString(),
                images.GetValueOrDefault(p.Id, Array.Empty<Guid>()),
                links.GetValueOrDefault(p.Id, Array.Empty<CatalogProductLinkInfo>()),
                inv?.QuantityOnHand, inv?.QuantityReserved, available, inv?.UnitCode);
        }).ToArray();

        int? remaining = limit < 0 ? null : Math.Max(0, limit - items.Length);
        return new MasterProductListResponse(items.Length, limit, remaining, items);
    }

    public async Task<MasterProductSummary> CreateMasterProductAsync(CreateProductRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var defaultCatalog = await db.Catalogs.AsNoTracking()
            .Where(c => c.Status != CatalogStatus.Archived)
            .OrderBy(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("Crea primero al menos un catálogo para registrar productos terminados.");

        var count = await db.Products.CountAsync(x => x.Status != ProductStatus.Archived, ct);
        EnsureBelowLimit(count, await entitlements.GetLimitAsync("products.per_catalog.max", ct), "Se alcanzó el límite de productos del plan.");
        await EnsureUniqueProductNameAsync(request.Name, null, fromCatalogEditor: false, ct);
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? await GenerateNextSkuAsync(ct) : request.Sku.Trim();
        await EnsureUniqueSkuAsync(sku, null, ct);

        var entity = new Product
        {
            TenantId = TenantId,
            CatalogId = defaultCatalog.Id,
            CategoryId = null,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Ingredients = request.Ingredients?.Trim(),
            Sku = sku,
            Price = request.Price,
            Currency = request.Currency,
            SortOrder = request.SortOrder,
            Status = ProductStatus.Active
        };
        db.Products.Add(entity);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new MasterProductSummary(entity.Id, entity.Name, entity.Description, entity.Ingredients, entity.Sku,
            entity.Price, entity.Currency, entity.Status.ToString(), Array.Empty<Guid>(), Array.Empty<CatalogProductLinkInfo>());
    }

    public async Task<MasterProductSummary> UpdateMasterProductAsync(Guid productId, UpdateProductRequest request, CancellationToken ct)
    {
        var entity = await db.Products.SingleOrDefaultAsync(x => x.Id == productId && x.Status != ProductStatus.Archived, ct)
            ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(entity.CatalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede editarse mientras exceda el límite vigente del plan gratuito.");
        await EnsureUniqueProductNameAsync(request.Name, productId, fromCatalogEditor: false, ct);
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
        if (sku is not null)
            await EnsureUniqueSkuAsync(sku, productId, ct);

        entity.Name = request.Name.Trim();
        entity.Description = request.Description?.Trim();
        entity.Ingredients = request.Ingredients?.Trim();
        entity.Sku = sku;
        entity.Price = request.Price;
        entity.Currency = request.Currency;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        if (request.SyncPriceToCatalogs)
        {
            var linkedCatalogs = await db.CatalogProducts
                .Where(x => x.ProductId == productId)
                .ToListAsync(ct);
            foreach (var link in linkedCatalogs)
            {
                link.PriceOverride = null;
                if (link.RegularPrice.HasValue && link.RegularPrice.Value <= request.Price)
                {
                    link.RegularPrice = null;
                }
                link.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync(ct);

        var all = await GetMasterProductsAsync(ct);
        return all.Items.Single(x => x.Id == productId);
    }

    public async Task ArchiveMasterProductAsync(Guid productId, CancellationToken ct)
    {
        var entity = await db.Products.SingleOrDefaultAsync(x => x.Id == productId && x.Status != ProductStatus.Archived, ct)
            ?? throw new KeyNotFoundException("Producto no encontrado.");
        if (!await entitlements.IsProductWithinLimitAsync(entity.CatalogId, productId, ct))
            throw new BusinessRuleException("Este producto se conserva y puede consultarse, pero no puede archivarse mientras exceda el límite vigente del plan gratuito.");
        entity.Status = ProductStatus.Archived;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        var links = await db.CatalogProducts.Where(x => x.ProductId == productId).ToListAsync(ct);
        if (links.Count > 0) db.CatalogProducts.RemoveRange(links);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductSummary> LinkProductToCatalogAsync(Guid catalogId, LinkCatalogProductRequest request, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        if (!request.CategoryId.HasValue)
            throw new BusinessRuleException("Debes seleccionar una categoría activa de este catálogo para vincular el producto.");
        await ValidateCategoryAsync(catalogId, request.CategoryId, ct);
        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.ProductId && x.Status != ProductStatus.Archived, ct)
            ?? throw new KeyNotFoundException("Producto maestro no encontrado.");

        if (!await db.ProductImages.AnyAsync(x => x.ProductId == request.ProductId, ct))
            throw new BusinessRuleException("Este producto no tiene imágenes. Agrégale al menos una imagen en Productos antes de vincularlo a un catálogo.");

        var effectivePrice = request.PriceOverride ?? product.Price;
        var regularPrice = NormalizeAndValidateRegularPrice(request.RegularPrice, effectivePrice);

        var existing = await db.CatalogProducts.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.ProductId == request.ProductId, ct);
        if (existing is not null)
        {
            existing.CategoryId = request.CategoryId;
            existing.PriceOverride = request.PriceOverride;
            existing.RegularPrice = regularPrice;
            existing.SortOrder = request.SortOrder;
            existing.IsVisible = true;
            existing.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            db.CatalogProducts.Add(new CatalogProduct
            {
                TenantId = TenantId,
                CatalogId = catalogId,
                ProductId = request.ProductId,
                CategoryId = request.CategoryId,
                PriceOverride = request.PriceOverride,
                RegularPrice = regularPrice,
                SortOrder = request.SortOrder,
                IsVisible = true
            });
        }
        await db.SaveChangesAsync(ct);

        var view = new Product
        {
            Id = product.Id, TenantId = product.TenantId, CatalogId = catalogId, CategoryId = request.CategoryId,
            Name = product.Name, Description = product.Description, Ingredients = product.Ingredients, Sku = product.Sku,
            Price = effectivePrice, Currency = product.Currency, Status = product.Status,
            SortOrder = request.SortOrder, CreatedAtUtc = product.CreatedAtUtc, UpdatedAtUtc = product.UpdatedAtUtc
        };
        return (await MapProductsAsync([view], ct, regularPricesByProduct: new Dictionary<Guid, decimal?> { [product.Id] = regularPrice })).Single();
    }

    public async Task UnlinkProductFromCatalogAsync(Guid catalogId, Guid productId, CancellationToken ct)
    {
        await GetCatalogAsync(catalogId, ct);
        var link = await db.CatalogProducts.SingleOrDefaultAsync(x => x.CatalogId == catalogId && x.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("El producto no está vinculado a este catálogo.");
        db.CatalogProducts.Remove(link);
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
        var publicLinks = await db.CatalogProducts.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == catalog.Catalog.TenantId && x.CatalogId == catalog.Catalog.Id && x.IsVisible)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        List<Product> products;
        if (publicLinks.Count > 0)
        {
            var linkedIds = publicLinks.Select(x => x.ProductId).ToArray();
            var productMap = await db.Products.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == catalog.Catalog.TenantId && linkedIds.Contains(x.Id) && x.Status == ProductStatus.Active)
                .ToDictionaryAsync(x => x.Id, ct);
            products = publicLinks
                .Where(l => productMap.ContainsKey(l.ProductId))
                .Select(l =>
                {
                    var p = productMap[l.ProductId];
                    return new Product
                    {
                        Id = p.Id, TenantId = p.TenantId, CatalogId = catalog.Catalog.Id, CategoryId = l.CategoryId,
                        Name = p.Name, Description = p.Description, Ingredients = p.Ingredients, Sku = p.Sku,
                        Price = l.PriceOverride ?? p.Price, Currency = p.Currency, Status = p.Status, SortOrder = l.SortOrder,
                        CreatedAtUtc = p.CreatedAtUtc, UpdatedAtUtc = p.UpdatedAtUtc
                    };
                }).ToList();
        }
        else
        {
            products = await db.Products.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == catalog.Catalog.TenantId && x.CatalogId == catalog.Catalog.Id && x.Status == ProductStatus.Active).OrderBy(x => x.SortOrder).ToListAsync(ct);
        }
        var regularPrices = publicLinks.ToDictionary(l => l.ProductId, l => l.RegularPrice);
        var publicProducts = (await MapProductsAsync(products, ct, ignoreFilters: true, regularPricesByProduct: regularPrices))
            .Select(x => new PublicProductSummary(x.Id, x.Name, x.Description, x.Ingredients, x.Price, x.Currency, x.CategoryId, x.ImageIds,
                x.RegularPrice.HasValue && x.RegularPrice.Value > x.Price ? x.RegularPrice : null))
            .ToArray();
        var design = await designs.GetPublicAsync(catalog.Catalog.Id, catalog.Catalog.TenantId, catalog.Business.Name, ct);
        var ordersEnabled = await entitlements.HasActiveModuleAsync(catalog.Catalog.TenantId, "ORDERS", ct);
        var canPrintPdf = (await entitlements.GetPremiumAccessStateAsync(catalog.Catalog.TenantId, ct)).HasAccess ||
            await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                   join plan in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals plan.Id
                   where subscription.TenantId == catalog.Catalog.TenantId && subscription.Status == SubscriptionStatus.Expired && !plan.IsFree
                   select subscription.Id).AnyAsync(ct);
        var operatingStatus = await businessSchedule.GetPublicOperatingStatusAsync(catalog.Catalog.TenantId, ct);
        var deliveryTariff = new PublicDeliveryTariffConfig(
            catalog.Business.IncludeDeliveryFeeInOrders,
            catalog.Business.AutoCalculateDeliveryFee,
            catalog.Business.DeliveryBaseFee,
            catalog.Business.DeliveryFeePerKm,
            catalog.Business.Latitude,
            catalog.Business.Longitude,
            catalog.Business.AllowDelivery,
            catalog.Business.AllowPickup,
            catalog.Business.AllowDineIn);
        return new PublicCatalog(catalog.Business.Name, catalog.Catalog.Name, catalog.Catalog.Slug, categories, publicProducts, design,
            ordersEnabled, catalog.Business.WhatsAppNumber, canPrintPdf, catalog.Business.Description, catalog.Business.FacebookUrl, catalog.Business.InstagramUrl, catalog.Business.TwitterUrl,
            IsActive: true, AlternativeCatalogs: [], OperatingStatus: operatingStatus, DeliveryTariff: deliveryTariff);
    }

    private async Task<IReadOnlyList<ProductSummary>> MapProductsAsync(IReadOnlyList<Product> products, CancellationToken ct, bool ignoreFilters = false, bool markReadOnlyProducts = false, IReadOnlyDictionary<Guid, decimal?>? regularPricesByProduct = null)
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
        return products.Select(x => new ProductSummary(
            x.Id, x.Name, x.Description, x.Ingredients, x.Sku, x.Price, x.Currency, x.Status.ToString(),
            x.CategoryId, images.GetValueOrDefault(x.Id, Array.Empty<Guid>()), readOnlyIds.Contains(x.Id),
            regularPricesByProduct != null && regularPricesByProduct.TryGetValue(x.Id, out var rp) ? rp : null)).ToArray();
    }

    private static decimal? NormalizeAndValidateRegularPrice(decimal? regularPrice, decimal effectivePrice)
    {
        if (!regularPrice.HasValue) return null;
        var rounded = Math.Round(regularPrice.Value, 2, MidpointRounding.AwayFromZero);
        if (rounded <= effectivePrice)
            throw new BusinessRuleException("El precio regular tachado debe ser mayor al precio final del producto en este catálogo.");
        return rounded;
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

    private async Task EnsureUniqueProductNameAsync(string rawName, Guid? excludeProductId, bool fromCatalogEditor, CancellationToken ct)
    {
        var target = NormalizeComparableName(rawName);
        if (string.IsNullOrEmpty(target)) return;
        var existing = await db.Products.AsNoTracking()
            .Where(x => x.Status != ProductStatus.Archived && (!excludeProductId.HasValue || x.Id != excludeProductId.Value))
            .Select(x => new { x.Name, x.Sku })
            .ToListAsync(ct);
        var duplicate = existing.FirstOrDefault(x => NormalizeComparableName(x.Name) == target);
        if (duplicate is null) return;
        var skuText = string.IsNullOrWhiteSpace(duplicate.Sku) ? "sin SKU" : duplicate.Sku;
        if (fromCatalogEditor)
            throw new BusinessRuleException($"Ya existe un producto llamado '{duplicate.Name}' (SKU: {skuText}). Usa «+ Agregar existente» para vincularlo a este catálogo sin duplicarlo, o usa un nombre distinto si es otra presentación.");
        throw new BusinessRuleException($"Ya existe un producto llamado '{duplicate.Name}' (SKU: {skuText}), elige un nombre distinto para darlo de alta.");
    }

    private static string NormalizeComparableName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace) { sb.Append(' '); lastWasSpace = true; }
            }
            else
            {
                sb.Append(char.ToLowerInvariant(ch));
                lastWasSpace = false;
            }
        }
        return sb.ToString().Trim();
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
