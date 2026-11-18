using CatalogosQR.Domain.Commerce;
using CatalogosQR.Application.Subscriptions;
using System.Net.Http.Json;
using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using System.Net.Http.Headers;

namespace CatalogosQR.IntegrationTests;

public sealed class RegistrationFlowTests
{
    [Fact]
    public async Task Registration_creates_user_business_membership_and_free_subscription()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = $"{Guid.NewGuid():N}@example.test",
            password = "ValidPassword1!",
            displayName = "Ana Negocios",
            businessName = "CafÃ© del Ãrbol"
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        var tenant = await db.Tenants.SingleAsync();
        var business = await db.Businesses.IgnoreQueryFilters().SingleAsync();
        var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
        var membership = await db.TenantUsers.SingleAsync();
        Assert.Equal(tenant.Id, business.TenantId);
        Assert.Equal("cafe-del-arbol", business.Slug);
        Assert.Equal(tenant.Id, subscription.TenantId);
        Assert.Equal("FREE", subscription.PlanCode);
        Assert.Equal(1, membership.Status);
        Assert.Single(await db.SubscriptionHistory.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Client_cannot_set_platform_admin_during_registration()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email, password = "ValidPassword1!", displayName = "User", businessName = "Tienda", isPlatformAdmin = true
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.False(user.IsPlatformAdmin);
    }

    [Fact]
    public async Task Identity_register_route_is_disabled_to_prevent_tenantless_accounts()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        var response = await client.PostAsJsonAsync("/api/identity/register", new { email, password = "ValidPassword1!" });

        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
        Assert.Null(await users.FindByEmailAsync(email));
    }

    [Fact]
    public async Task Free_plan_limits_catalogs_categories_and_products_and_public_catalog_has_qr()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        
        var publicPlans = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.PublicPlanSummary[]>("/api/plans/public");
        Assert.Contains(publicPlans!, x => x.Code == "FREE" && x.ProductLimit == 5);
        
        var (email, password) = await RegisterAsync(client, "Mi Tienda");
        await LoginAsync(client, email, password);

        var currentSubscription = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.NotNull(currentSubscription);
        Assert.Equal("FREE", currentSubscription.PlanCode);
        Assert.Equal(5, currentSubscription.ProductLimit);
        Assert.Single(await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionHistoryItem[]>("/api/subscriptions/history") ?? []);
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "MenÃº", slug = $"menu-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Created, catalogResponse.StatusCode);
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);

        var overCatalog = await client.PostAsJsonAsync("/api/catalogs", new { name = "Segundo", slug = $"seg-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, overCatalog.StatusCode);
        var category = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/categories", new { name = "Bebidas" });
        Assert.Equal(System.Net.HttpStatusCode.Created, category.StatusCode);
        var categoryDetails = await category.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CategorySummary>();
        Assert.NotNull(categoryDetails);
        var overCategory = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/categories", new { name = "Comida" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, overCategory.StatusCode);

        Guid firstProductId = Guid.Empty;
        for (var i = 1; i <= 5; i++)
        {
            var productResponse = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = $"Producto {i}", price = 20.00m, categoryId = (Guid?)null });
            Assert.True(productResponse.StatusCode == System.Net.HttpStatusCode.Created, await productResponse.Content.ReadAsStringAsync());
            var product = await productResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
            if (i == 1) firstProductId = product!.Id;
        }
        var overProduct = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Producto 6", price = 20.00m });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, overProduct.StatusCode);
        using (var upload = new MultipartFormDataContent())
        {
            upload.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'></svg>")), "file", "image.svg");
            var imageResponse = await client.PostAsync($"/api/catalogs/products/{Guid.NewGuid()}/images", upload);
            Assert.Equal(System.Net.HttpStatusCode.Conflict, imageResponse.StatusCode);
        }
        using var validUpload = new MultipartFormDataContent();
        var onePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+j/loAAAAASUVORK5CYII=");
        var pngContent = new ByteArrayContent(onePixelPng);
        pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        validUpload.Add(pngContent, "file", "product.png");
        var uploaded = await client.PostAsync($"/api/catalogs/products/{firstProductId}/images", validUpload);
        Assert.True(uploaded.StatusCode == System.Net.HttpStatusCode.Created, await uploaded.Content.ReadAsStringAsync());
        var image = await uploaded.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ImageUploadResult>();
        Assert.NotNull(image);

        var categorizeImageProduct = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{firstProductId}", new { name = "Producto 1", price = 20.00m, currency = "MXN", categoryId = categoryDetails.Id });
        Assert.Equal(System.Net.HttpStatusCode.OK, categorizeImageProduct.StatusCode);

        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        var publicCatalog = await client.GetAsync($"/api/public/catalogs/{catalog.Slug}");
        Assert.Equal(System.Net.HttpStatusCode.OK, publicCatalog.StatusCode);
        var publicDetails = await publicCatalog.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>();
        Assert.NotNull(publicDetails);
        var publicProduct = Assert.Single(publicDetails.Products, product => product.Id == firstProductId);
        Assert.Equal(categoryDetails.Id, publicProduct.CategoryId);
        Assert.Contains(image.Id, publicProduct.ImageIds);
        var publicImage = await client.GetAsync(image.Url);
        Assert.Equal(System.Net.HttpStatusCode.OK, publicImage.StatusCode);
        Assert.Equal("image/png", publicImage.Content.Headers.ContentType?.MediaType);
        var qr = await client.GetStringAsync($"/api/public/catalogs/{catalog.Slug}/qr.svg");
        Assert.Contains("CatÃ¡logosQR", qr);
    }

    [Fact]
    public async Task Free_product_limit_changes_are_read_from_database_and_preserve_existing_products()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Negocio con cuota variable");
        await LoginAsync(client, email, password);
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Productos", slug = $"lim-{Guid.NewGuid():N}"[..12] });
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.Equal(System.Net.HttpStatusCode.Created, catalogResponse.StatusCode);
        Assert.NotNull(catalog);

        for (var i = 1; i <= 5; i++)
            Assert.Equal(System.Net.HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = $"Producto {i}", price = 5m })).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var plan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "FREE");
            plan.ProductLimit = 3;
            await db.SaveChangesAsync();
        }
        var reducedPlan = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.Equal(3, reducedPlan!.ProductLimit);
        Assert.Equal(5, (await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary[]>($"/api/catalogs/{catalog.Id}/products"))!.Length);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Producto bloqueado", price = 5m })).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var plan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "FREE");
            plan.ProductLimit = 10;
            await db.SaveChangesAsync();
        }
        var publicPlans = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.PublicPlanSummary[]>("/api/plans/public");
        Assert.Contains(publicPlans!, x => x.Code == "FREE" && x.ProductLimit == 10);
        var increasedPlan = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.Equal(10, increasedPlan!.ProductLimit);
        for (var i = 6; i <= 10; i++)
            Assert.Equal(System.Net.HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = $"Producto {i}", price = 5m })).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Producto 11", price = 5m })).StatusCode);
    }

    [Fact]
    public async Task Expired_premium_keeps_all_products_visible_but_locks_products_over_free_quota()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Premium vencido");
        await LoginAsync(client, email, password);
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "MenÃº", slug = $"exp-{Guid.NewGuid():N}"[..12] });
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.Equal(System.Net.HttpStatusCode.Created, catalogResponse.StatusCode);
        Assert.NotNull(catalog);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var freePlan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "FREE");
            freePlan.ProductLimit = 7;
            await db.SaveChangesAsync();
        }
        for (var index = 1; index <= 7; index++)
            Assert.Equal(System.Net.HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = $"Producto {index}", price = 10m })).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var freePlan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "FREE");
            var premiumPlan = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderByDescending(x => x.Version).FirstAsync();
            freePlan.ProductLimit = 5;
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            subscription.SubscriptionPlanId = premiumPlan.Id;
            subscription.PlanCode = premiumPlan.Code;
            subscription.PlanVersion = premiumPlan.Version;
            subscription.PriceSnapshot = premiumPlan.Price;
            subscription.ActivationPriceSnapshot = premiumPlan.ActivationPrice;
            subscription.BillingPeriod = premiumPlan.BillingPeriod;
            subscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            subscription.StartedAtUtc = DateTime.UtcNow.AddMonths(-1);
            subscription.CurrentPeriodStartUtc = DateTime.UtcNow.AddMonths(-1);
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(-3);
            await db.SaveChangesAsync();
        }

        var grace = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.Equal("PREMIUM", grace!.EffectivePlanCode);
        Assert.True(grace.HasPremiumAccess);
        Assert.True(grace.IsInGracePeriod);
        Assert.Equal(-1, grace.ProductLimit);
        var productsInGrace = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary[]>($"/api/catalogs/{catalog.Id}/products");
        Assert.All(productsInGrace!, product => Assert.False(product.IsReadOnly));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.PlanCode == "PREMIUM");
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(-6);
            await db.SaveChangesAsync();
        }

        var current = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.Equal("FREE", current!.EffectivePlanCode);
        Assert.Equal("Expired", current.Status);
        Assert.Equal(5, current.ProductLimit);

        var products = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary[]>($"/api/catalogs/{catalog.Id}/products");
        Assert.Equal(7, products!.Length);
        Assert.Equal(2, products.Count(x => x.IsReadOnly));

        var locked = products.First(x => x.IsReadOnly);
        var lockedEdit = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{locked.Id}", new { name = "EdiciÃ³n bloqueada", price = 15m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, lockedEdit.StatusCode);
        var editable = products.First(x => !x.IsReadOnly);
        var allowedEdit = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{editable.Id}", new { name = "EdiciÃ³n permitida", price = 15m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.OK, allowedEdit.StatusCode);
        var extra = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Producto adicional", price = 10m });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, extra.StatusCode);

        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        var publicCatalog = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{catalog.Slug}");
        Assert.Equal(7, publicCatalog!.Products.Count);

        await LoginAsync(client, email, password);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var expired = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.PlanCode == "PREMIUM" && x.Status == CatalogosQR.Domain.Shared.SubscriptionStatus.Active);
            var premiumPlan = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderByDescending(x => x.Version).FirstAsync();
            var now = DateTime.UtcNow;
            db.Subscriptions.Add(new CatalogosQR.Domain.Commerce.Subscription
            {
                TenantId = expired.TenantId,
                SubscriptionPlanId = premiumPlan.Id,
                PlanVersion = premiumPlan.Version,
                PlanCode = premiumPlan.Code,
                PriceSnapshot = premiumPlan.Price,
                ActivationPriceSnapshot = premiumPlan.ActivationPrice,
                Currency = premiumPlan.Currency,
                BillingPeriod = premiumPlan.BillingPeriod,
                Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active,
                StartedAtUtc = now,
                CurrentPeriodStartUtc = now,
                CurrentPeriodEndUtc = now.AddDays(30)
            });
            await db.SaveChangesAsync();
        }
        var restoredProducts = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary[]>($"/api/catalogs/{catalog.Id}/products");
        Assert.All(restoredProducts!, product => Assert.False(product.IsReadOnly));
        var restored = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{locked.Id}", new { name = "Producto restaurado", price = 15m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.OK, restored.StatusCode);
    }

    [Fact]
    public async Task Submitted_transfer_does_not_activate_premium_until_admin_review()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Comercio");
        await LoginAsync(client, email, password);
        var submitted = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { planCode = "PREMIUM", modules = new[] { "ORDERS", "INVENTORY" }, amount = 500m, reference = "REF-123", transferDateUtc = DateTime.UtcNow });
        Assert.Equal(System.Net.HttpStatusCode.Accepted, submitted.StatusCode);
        var receipt = await submitted.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.NotNull(receipt);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var payment = await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.PaymentId);
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.SubscriptionId);
            Assert.Equal(CatalogosQR.Domain.Shared.PaymentStatus.Submitted, payment.Status);
            Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.PendingActivation, subscription.Status);
        }
        var forbidden = await client.PostAsJsonAsync($"/api/payments/admin/{receipt.PaymentId}/review", new { approve = true });
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var adminClient = factory.CreateClient();

        var result = await RegisterAsync(adminClient, "Comercio administraciÃ³n");

        var (adminEmail, adminPassword) = result;

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(adminEmail);
            Assert.NotNull(user);
            user.IsPlatformAdmin = true; // Trusted test setup; this flag is not accepted by public endpoints.
            Assert.True((await manager.UpdateAsync(user)).Succeeded);
        }
        await LoginAsync(adminClient, adminEmail, adminPassword);
        var pending = await adminClient.GetFromJsonAsync<CatalogosQR.Application.Payments.PaymentReviewItem[]>("/api/payments/admin/pending");
        Assert.Contains(pending!, x => x.PaymentId == receipt.PaymentId);
        var reviewed = await adminClient.PostAsJsonAsync($"/api/payments/admin/{receipt.PaymentId}/review", new { approve = true, note = "Transferencia conciliada" });
        Assert.Equal(System.Net.HttpStatusCode.OK, reviewed.StatusCode);
        using var finalScope = factory.Services.CreateScope();
        var finalDb = finalScope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        Assert.Equal(CatalogosQR.Domain.Shared.PaymentStatus.Verified, (await finalDb.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.PaymentId)).Status);
        var activeSubscription = await finalDb.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.SubscriptionId);
        Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Active, activeSubscription.Status);
        Assert.NotNull(activeSubscription.CurrentPeriodEndUtc);

        var firstExpiry = activeSubscription.CurrentPeriodEndUtc;
        var renewalSubmission = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { planCode = "PREMIUM", modules = new[] { "ORDERS", "INVENTORY" }, amount = 500m, reference = "REF-RENEW-1", transferDateUtc = DateTime.UtcNow });
        Assert.Equal(System.Net.HttpStatusCode.Accepted, renewalSubmission.StatusCode);
        var renewalReceipt = await renewalSubmission.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.NotNull(renewalReceipt);
        Assert.Equal(receipt.SubscriptionId, renewalReceipt.SubscriptionId);
        var renewalReview = await adminClient.PostAsJsonAsync($"/api/payments/admin/{renewalReceipt.PaymentId}/review", new { approve = true, note = "Mensualidad conciliada" });
        Assert.Equal(System.Net.HttpStatusCode.OK, renewalReview.StatusCode);
        await finalDb.Entry(activeSubscription).ReloadAsync();
        Assert.Equal(firstExpiry, activeSubscription.CurrentPeriodEndUtc);
        Assert.Equal("PREMIUM", activeSubscription.PlanCode);
        Assert.Equal(firstExpiry, activeSubscription.PendingStartsAtUtc);
        Assert.True(activeSubscription.PendingEndsAtUtc > firstExpiry);
        var adminSubscriptions = await adminClient.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.AdminSubscriptionItem[]>("/api/admin/subscriptions");
        Assert.Contains(adminSubscriptions!, x => x.Id == receipt.SubscriptionId);
        var suspend = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{receipt.SubscriptionId}/status", new { status = "Suspended", reason = "RevisiÃ³n manual" });
        Assert.Equal(System.Net.HttpStatusCode.OK, suspend.StatusCode);
        await finalDb.Entry(activeSubscription).ReloadAsync();
        Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Suspended, activeSubscription.Status);
    }

    [Fact]
    public async Task Superadmin_can_reject_a_transfer_without_activating_the_subscription()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Negocio con rechazo");
        await LoginAsync(client, email, password);
        var submitted = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { planCode = "PREMIUM", modules = new[] { "ORDERS", "INVENTORY" }, amount = 500m, reference = "REF-REJECT", transferDateUtc = DateTime.UtcNow });
        var receipt = await submitted.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.NotNull(receipt);
        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(email);
            Assert.NotNull(user);
            user.IsPlatformAdmin = true;
            Assert.True((await manager.UpdateAsync(user)).Succeeded);
        }
        await LoginAsync(client, email, password);
        var response = await client.PostAsJsonAsync($"/api/payments/admin/{receipt.PaymentId}/review", new { approve = false, note = "No se encontrÃ³ la transferencia" });
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        using var finalScope = factory.Services.CreateScope();
        var db = finalScope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        Assert.Equal(CatalogosQR.Domain.Shared.PaymentStatus.Rejected, (await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.PaymentId)).Status);
        Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Canceled, (await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.SubscriptionId)).Status);
    }

    [Fact]
    public async Task Tenant_cannot_manage_another_tenants_catalog()
    {
        await using var factory = new TestApiFactory();
        using var firstClient = factory.CreateClient();
        var (firstEmail, firstPassword) = await RegisterAsync(firstClient, "Negocio Uno");
        await LoginAsync(firstClient, firstEmail, firstPassword);
        var create = await firstClient.PostAsJsonAsync("/api/catalogs", new { name = "CatÃ¡logo privado", slug = $"priv-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Created, create.StatusCode);
        var catalog = await create.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);

        using var secondClient = factory.CreateClient();
        var (secondEmail, secondPassword) = await RegisterAsync(secondClient, "Negocio Dos");
        await LoginAsync(secondClient, secondEmail, secondPassword);
        var inaccessible = await secondClient.PutAsJsonAsync($"/api/catalogs/{catalog.Id}", new { name = "Intento de intrusiÃ³n", description = (string?)null });
        Assert.Equal(System.Net.HttpStatusCode.NotFound, inaccessible.StatusCode);
        var privateDesign = await secondClient.GetAsync($"/api/catalogs/{catalog.Id}/design");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, privateDesign.StatusCode);
    }

    [Fact]
    public async Task Catalog_design_is_locked_on_free_and_applied_to_premium_public_catalog()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Taller del Sol");
        await LoginAsync(client, email, password);
        var created = await client.PostAsJsonAsync("/api/catalogs", new { name = "Carta", slug = $"dsg-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Created, created.StatusCode);
        var catalog = await created.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);

        var freeDesign = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogDesignDetails>($"/api/catalogs/{catalog.Id}/design");
        Assert.NotNull(freeDesign);
        Assert.False(freeDesign.IsCustomizationEnabled);
        Assert.Equal("none", freeDesign.BackgroundCode);
        var denied = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/design", new { themeCode = "modern", fontCode = "serif", primaryColor = "#123456", accentColor = "#ABCDEF", brandName = "Taller del Sol" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, denied.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var tenant = await db.Catalogs.IgnoreQueryFilters().Where(x => x.Id == catalog.Id).Select(x => x.TenantId).SingleAsync();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenant);
            var premiumPlan = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderByDescending(x => x.Version).FirstAsync();
            subscription.SubscriptionPlanId = premiumPlan.Id;
            subscription.PlanCode = premiumPlan.Code;
            subscription.PlanVersion = premiumPlan.Version;
            subscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            subscription.StartedAtUtc = DateTime.UtcNow;
            subscription.CurrentPeriodStartUtc = DateTime.UtcNow;
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            await db.SaveChangesAsync();
        }

        var updated = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/design", new { themeCode = "modern", fontCode = "serif", primaryColor = "#123456", accentColor = "#ABCDEF", brandName = "Taller del Sol", backgroundCode = "tacos-watermark" });
        Assert.Equal(System.Net.HttpStatusCode.OK, updated.StatusCode);
        var details = await updated.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogDesignDetails>();
        Assert.NotNull(details);
        Assert.True(details.IsCustomizationEnabled);
        Assert.Equal("modern", details.ThemeCode);
        Assert.Equal("tacos-watermark", details.BackgroundCode);
        var invalidBackground = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/design", new { themeCode = "modern", fontCode = "serif", primaryColor = "#123456", accentColor = "#ABCDEF", brandName = "Taller del Sol", backgroundCode = "../../external" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, invalidBackground.StatusCode);

        using var logoContent = new MultipartFormDataContent();
        var png = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        png.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        logoContent.Add(png, "file", "logo.png");
        var logoResponse = await client.PostAsync($"/api/catalogs/{catalog.Id}/design/logo", logoContent);
        Assert.Equal(System.Net.HttpStatusCode.Created, logoResponse.StatusCode);
        var logo = await logoResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogLogoUpload>();
        Assert.NotNull(logo);

        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        var publicCatalog = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{catalog.Slug}");
        Assert.NotNull(publicCatalog?.Design);
        Assert.Equal("Taller del Sol", publicCatalog.Design.BrandName);
        Assert.Equal("#123456", publicCatalog.Design.PrimaryColor);
        Assert.Equal("tacos-watermark", publicCatalog.Design.BackgroundCode);
        Assert.Equal(logo.Id, publicCatalog.Design.LogoId);
        var publicLogo = await client.GetAsync(logo.Url);
        Assert.Equal(System.Net.HttpStatusCode.OK, publicLogo.StatusCode);
        Assert.Equal("image/png", publicLogo.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Order_is_saved_pending_and_inventory_is_deducted_on_accept_then_returned_if_canceled_before_delivery()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var result = await RegisterAsync(client, "TaquerÃ­a de prueba");

        var (email, password) = result;
        await LoginAsync(client, email, password);

        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "MenÃº", slug = $"ord-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Created, catalogResponse.StatusCode);
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);
        var productResponse = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Taco", description = "Pastor", price = 25m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Created, productResponse.StatusCode);
        var product = await productResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        Assert.NotNull(product);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);

        Guid tenantId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            tenantId = subscription.TenantId;
            var premium = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderByDescending(x => x.Version).FirstAsync();
            subscription.SubscriptionPlanId = premium.Id;
            subscription.PlanCode = premium.Code;
            subscription.PlanVersion = premium.Version;
            subscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            subscription.StartedAtUtc = DateTime.UtcNow;
            subscription.CurrentPeriodStartUtc = DateTime.UtcNow;
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            foreach (var code in new[] { "ORDERS", "INVENTORY" })
            {
                var module = await db.PlatformModules.SingleAsync(x => x.Code == code);
                db.TenantModuleSubscriptions.Add(new TenantModuleSubscription
                {
                    TenantId = tenantId, PlatformModuleId = module.Id, Status = PlatformModuleStatus.Active,
                    StartedAtUtc = DateTime.UtcNow, Reason = "Prueba de integraciÃ³n"
                });
            }
            await db.SaveChangesAsync();
        }

        var contact = await client.PutAsJsonAsync("/api/business/contact", new { whatsAppNumber = "5215512345678" });
        Assert.Equal(System.Net.HttpStatusCode.OK, contact.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/inventory/products/{product.Id}", new { unitCode = "pza", initialQuantity = 5m, reorderLevel = 1m })).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/inventory/settings/control-stock", new { enabled = true })).StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "MarÃ­a LÃ³pez", customerPhone = "5512345678", fulfillmentType = 1,
                items = new[] { new { productId = product.Id, quantity = 2m } }
            })
        };
        var orderIdempotencyKey = Guid.NewGuid().ToString("N");
        request.Headers.Add("Idempotency-Key", orderIdempotencyKey);
        var createdOrderResponse = await client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, createdOrderResponse.StatusCode);
        var receipt = await createdOrderResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal("PendingConfirmation", receipt.Status);
        Assert.Equal("5215512345678", receipt.WhatsAppNumber);

        using var duplicateRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "MarÃ­a LÃ³pez", customerPhone = "5512345678", fulfillmentType = 1,
                items = new[] { new { productId = product.Id, quantity = 2m } }
            })
        };
        duplicateRequest.Headers.Add("Idempotency-Key", orderIdempotencyKey);
        using var duplicateResponse = await client.SendAsync(duplicateRequest);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, duplicateResponse.StatusCode);
        var duplicateReceipt = await duplicateResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        Assert.Equal(receipt.Id, duplicateReceipt?.Id);

        await LoginAsync(client, email, password);
        var notifications = await client.GetFromJsonAsync<CatalogosQR.Application.Orders.BusinessNotificationSummary[]>("/api/orders/notifications?unreadOnly=true");
        Assert.Contains(notifications!, n => n.OrderId == receipt.Id);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{receipt.Id}/accept", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var inventory = await db.InventoryItems.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenantId && x.ProductId == product.Id);
            Assert.Equal(3m, inventory.QuantityOnHand);
        }
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{receipt.Id}/cancel", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var inventory = await db.InventoryItems.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenantId && x.ProductId == product.Id);
            Assert.Equal(5m, inventory.QuantityOnHand);
            var order = await db.Orders.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.Id);
            Assert.NotNull(order.StockReturnedAtUtc);
            Assert.Equal(3, await db.OrderStatusHistory.IgnoreQueryFilters().CountAsync(x => x.OrderId == receipt.Id));
        }

        async Task<CatalogosQR.Application.Orders.PublicOrderReceipt> CreateAnotherOrderAsync()
        {
            client.DefaultRequestHeaders.Authorization = null;
            using var newRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
            {
                Content = JsonContent.Create(new
                {
                    customerName = "MarÃ­a LÃ³pez", customerPhone = "5512345678", fulfillmentType = 2, tableNumber = "4",
                    items = new[] { new { productId = product.Id, quantity = 1m } }
                })
            };
            newRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            using var response = await client.SendAsync(newRequest);
            Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>())!;
        }

        var rejected = await CreateAnotherOrderAsync();
        await LoginAsync(client, email, password);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{rejected.Id}/reject", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            Assert.Equal(5m, (await db.InventoryItems.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenantId && x.ProductId == product.Id)).QuantityOnHand);
        }

        var delivered = await CreateAnotherOrderAsync();
        await LoginAsync(client, email, password);
        foreach (var action in new[] { "accept", "prepare", "ready", "deliver", "cancel" })
            Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{delivered.Id}/{action}", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            Assert.Equal(4m, (await db.InventoryItems.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenantId && x.ProductId == product.Id)).QuantityOnHand);
            var order = await db.Orders.IgnoreQueryFilters().SingleAsync(x => x.Id == delivered.Id);
            Assert.Null(order.StockReturnedAtUtc);
            Assert.Contains(await db.BusinessNotifications.IgnoreQueryFilters().Where(x => x.OrderId == delivered.Id).ToListAsync(), x => x.Type == "MANUAL_STOCK_ENTRY");
        }
    }

    [Fact]
    public async Task Orders_module_works_when_inventory_module_is_not_active()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Negocio solo pedidos");
        await LoginAsync(client, email, password);
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "MenÃº", slug = $"solo-{Guid.NewGuid():N}"[..12] });
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);
        var productResponse = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Torta", price = 45m, currency = "MXN" });
        var product = await productResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        Assert.NotNull(product);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);

        Guid tenantId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            tenantId = subscription.TenantId;
            var premium = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderBy(x => x.Version).FirstAsync();
            subscription.SubscriptionPlanId = premium.Id;
            subscription.PlanCode = premium.Code;
            subscription.PlanVersion = premium.Version;
            subscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            subscription.StartedAtUtc = DateTime.UtcNow;
            subscription.CurrentPeriodStartUtc = DateTime.UtcNow;
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            var ordersModule = await db.PlatformModules.SingleAsync(x => x.Code == "ORDERS");
            db.TenantModuleSubscriptions.Add(new TenantModuleSubscription
            {
                TenantId = tenantId, PlatformModuleId = ordersModule.Id, Status = PlatformModuleStatus.Active,
                StartedAtUtc = DateTime.UtcNow, Reason = "Pedidos sin inventario"
            });
            await db.SaveChangesAsync();
        }
        client.DefaultRequestHeaders.Authorization = null;
        var publicCatalog = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{catalog.Slug}");
        Assert.True(publicCatalog?.OrdersEnabled);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Cliente", customerPhone = "5512345678", fulfillmentType = 1,
                items = new[] { new { productId = product.Id, quantity = 1m } }
            })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        using var response = await client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        Assert.NotNull(receipt);
        await LoginAsync(client, email, password);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{receipt.Id}/accept", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
        using var finalScope = factory.Services.CreateScope();
        var finalDb = finalScope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        Assert.Empty(await finalDb.InventoryItems.IgnoreQueryFilters().Where(x => x.TenantId == tenantId).ToListAsync());
        Assert.Equal(CatalogosQR.Domain.Commerce.OrderStatus.Accepted, (await finalDb.Orders.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.Id)).Status);
    }

    [Fact]
    public async Task Superadmin_module_activation_requires_current_premium_and_admin_list_explains_plan_status()
    {
        await using var factory = new TestApiFactory();
        using var freeClient = factory.CreateClient();
        var (adminEmail, adminPassword) = await RegisterAsync(freeClient, "Negocio Free");
        using var premiumClient = factory.CreateClient();
        var (premiumEmail, premiumPassword) = await RegisterAsync(premiumClient, "Negocio Premium");
        using var expiredClient = factory.CreateClient();
        var (expiredEmail, expiredPassword) = await RegisterAsync(expiredClient, "Negocio vencido");

        Guid freeTenantId;
        Guid premiumTenantId;
        Guid expiredTenantId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            Assert.NotNull(adminUser);
            adminUser.IsPlatformAdmin = true;
            Assert.True((await userManager.UpdateAsync(adminUser)).Succeeded);
            freeTenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == adminUser.Id).Select(x => x.TenantId).SingleAsync();
            var premiumUser = await userManager.FindByEmailAsync(premiumEmail);
            var expiredUser = await userManager.FindByEmailAsync(expiredEmail);
            Assert.NotNull(premiumUser);
            Assert.NotNull(expiredUser);
            premiumTenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == premiumUser.Id).Select(x => x.TenantId).SingleAsync();
            expiredTenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == expiredUser.Id).Select(x => x.TenantId).SingleAsync();
            var premiumPlan = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderByDescending(x => x.Version).FirstAsync();
            var premiumSubscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.TenantId == premiumTenantId);
            premiumSubscription.SubscriptionPlanId = premiumPlan.Id;
            premiumSubscription.PlanCode = premiumPlan.Code;
            premiumSubscription.PlanVersion = premiumPlan.Version;
            premiumSubscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            premiumSubscription.StartedAtUtc = DateTime.UtcNow;
            premiumSubscription.CurrentPeriodStartUtc = DateTime.UtcNow;
            premiumSubscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            var expiredSubscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.TenantId == expiredTenantId);
            expiredSubscription.SubscriptionPlanId = premiumPlan.Id;
            expiredSubscription.PlanCode = premiumPlan.Code;
            expiredSubscription.PlanVersion = premiumPlan.Version;
            expiredSubscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Expired;
            expiredSubscription.StartedAtUtc = DateTime.UtcNow.AddMonths(-2);
            expiredSubscription.CurrentPeriodStartUtc = DateTime.UtcNow.AddMonths(-2);
            expiredSubscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }

        await LoginAsync(freeClient, adminEmail, adminPassword);
        var rows = await freeClient.GetFromJsonAsync<CatalogosQR.Application.Orders.AdminModuleSubscriptionSummary[]>("/api/admin/modules/subscriptions");
        Assert.NotNull(rows);
        var freeRow = Assert.Single(rows, x => x.TenantId == freeTenantId && x.ModuleCode == "ORDERS");
        var premiumRow = Assert.Single(rows, x => x.TenantId == premiumTenantId && x.ModuleCode == "ORDERS");
        var expiredRow = Assert.Single(rows, x => x.TenantId == expiredTenantId && x.ModuleCode == "ORDERS");
        Assert.False(freeRow.HasActivePremium);
        Assert.Equal("FREE", freeRow.CurrentPlanCode);
        Assert.True(premiumRow.HasActivePremium);
        Assert.Equal("PREMIUM", premiumRow.CurrentPlanCode);
        Assert.False(expiredRow.HasActivePremium);
        Assert.Equal("Expired", expiredRow.CurrentPlanStatus);

        var deniedFree = await freeClient.PutAsJsonAsync($"/api/admin/modules/{freeTenantId}/ORDERS", new { active = true, reason = "No debe activarse" });
        var deniedExpired = await freeClient.PutAsJsonAsync($"/api/admin/modules/{expiredTenantId}/ORDERS", new { active = true, reason = "Premium vencido" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, deniedFree.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, deniedExpired.StatusCode);
        var allowedPremium = await freeClient.PutAsJsonAsync($"/api/admin/modules/{premiumTenantId}/ORDERS", new { active = true, reason = "Aprobado" });
        Assert.Equal(System.Net.HttpStatusCode.OK, allowedPremium.StatusCode);
    }

    [Fact]
    public async Task Transfer_reference_in_day_four_extends_grace_once_and_only_once()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Plan con gracia extendida");
        await LoginAsync(client, email, password);
        Guid tenantId; Guid subscriptionId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            tenantId = (await db.Tenants.SingleAsync()).Id;
            var plan = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM" && x.IsPublished).OrderByDescending(x => x.Version).FirstAsync();
            var now = DateTime.UtcNow;
            var sub = new CatalogosQR.Domain.Commerce.Subscription { TenantId = tenantId, SubscriptionPlanId = plan.Id, PlanCode = plan.Code, PlanVersion = plan.Version, PriceSnapshot = plan.Price, Currency = plan.Currency, BillingPeriod = plan.BillingPeriod, Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active, StartedAtUtc = now.AddMonths(-1), CurrentPeriodStartUtc = now.AddMonths(-1), CurrentPeriodEndUtc = now.AddDays(-4) };
            db.Subscriptions.Add(sub); await db.SaveChangesAsync(); subscriptionId = sub.Id;
        }
        var body = new { planCode = "PREMIUM", modules = new[] { "ORDERS", "INVENTORY" }, amount = 500m, reference = "DAY-4-REF" };
        var firstResponse = await client.PostAsJsonAsync("/api/payments/bank-transfers", body);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.NotNull(first?.ExtendedGraceEndsAtUtc);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.Id == subscriptionId);
            Assert.True(subscription.GraceExtensionUsed);
            Assert.Equal(subscription.CurrentPeriodEndUtc!.Value.AddDays(8), subscription.GraceReviewExtendedUntilUtc);
            var payment = await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == first.PaymentId);
            payment.Status = CatalogosQR.Domain.Shared.PaymentStatus.Rejected;
            await db.SaveChangesAsync();
        }
        var secondResponse = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { planCode = "PREMIUM", modules = new[] { "ORDERS", "INVENTORY" }, amount = 500m, reference = "DAY-4-REF-2" });
        Assert.Equal(System.Net.HttpStatusCode.Accepted, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.Null(second?.ExtendedGraceEndsAtUtc);
    }

    [Fact]
    public async Task Transfer_reference_in_first_three_grace_days_does_not_extend_period()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Plan con gracia normal");
        await LoginAsync(client, email, password);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var tenantId = (await db.Tenants.SingleAsync()).Id;
            var plan = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM" && x.IsPublished).OrderByDescending(x => x.Version).FirstAsync();
            var now = DateTime.UtcNow;
            db.Subscriptions.Add(new CatalogosQR.Domain.Commerce.Subscription { TenantId = tenantId, SubscriptionPlanId = plan.Id, PlanCode = plan.Code, PlanVersion = plan.Version, PriceSnapshot = plan.Price, Currency = plan.Currency, BillingPeriod = plan.BillingPeriod, Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active, StartedAtUtc = now.AddMonths(-1), CurrentPeriodStartUtc = now.AddMonths(-1), CurrentPeriodEndUtc = now.AddDays(-2) });
            await db.SaveChangesAsync();
        }
        var response = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { planCode = "PREMIUM", modules = Array.Empty<string>(), amount = 500m, reference = "DAY-2-REF" });
        Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.Null(receipt?.ExtendedGraceEndsAtUtc);
    }

    [Fact]
    public async Task Tenant_invitations_enforce_seats_and_existing_members_keep_free_access_after_downgrade()
    {
        await using var factory = new TestApiFactory();
        using var ownerClient = factory.CreateClient();
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Negocio con equipo");
        await LoginAsync(ownerClient, ownerEmail, ownerPassword);
        var deniedOnFree = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "member@example.test" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, deniedOnFree.StatusCode);

        Guid tenantId; Guid paidSubscriptionId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            tenantId = (await db.Tenants.SingleAsync()).Id;
            var plan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL" && x.IsPublished);
            var now = DateTime.UtcNow;
            var subscription = new CatalogosQR.Domain.Commerce.Subscription { TenantId = tenantId, SubscriptionPlanId = plan.Id, PlanCode = plan.Code, PlanVersion = plan.Version, PriceSnapshot = plan.Price, Currency = plan.Currency, BillingPeriod = plan.BillingPeriod, Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active, StartedAtUtc = now, CurrentPeriodStartUtc = now, CurrentPeriodEndUtc = now.AddDays(30) };
            db.Subscriptions.Add(subscription); await db.SaveChangesAsync(); paidSubscriptionId = subscription.Id;
        }

        var create = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "member@example.test" });
        Assert.Equal(System.Net.HttpStatusCode.OK, create.StatusCode);
        var invitation = await create.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantInvitationResult>();
        Assert.NotNull(invitation);
        using var inviteeClient = factory.CreateClient();
        var accept = await inviteeClient.PostAsJsonAsync("/api/tenant/invitations/accept", new { token = invitation.Token, email = invitation.Email, displayName = "Miembro", password = "AnotherPassword1!" });
        Assert.Equal(System.Net.HttpStatusCode.OK, accept.StatusCode);
        var repeated = await inviteeClient.PostAsJsonAsync("/api/tenant/invitations/accept", new { token = invitation.Token, email = invitation.Email, displayName = "Miembro", password = "AnotherPassword1!" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, repeated.StatusCode);
        await LoginAsync(inviteeClient, "member@example.test", "AnotherPassword1!");
        Assert.Equal(System.Net.HttpStatusCode.OK, (await inviteeClient.GetAsync("/api/subscriptions/current")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.Id == paidSubscriptionId);
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(-9);
            await db.SaveChangesAsync();
        }
        var downgraded = await inviteeClient.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.Equal("FREE", downgraded!.EffectivePlanCode);
        var deniedAfterDowngrade = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "third@example.test" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, deniedAfterDowngrade.StatusCode);
    }

    [Fact]
    public async Task Registration_or_invitation_rejects_email_already_associated_with_another_tenant()
    {
        await using var factory = new TestApiFactory();
        using var ownerClient = factory.CreateClient();
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Negocio invitante");
        await LoginAsync(ownerClient, ownerEmail, ownerPassword);

        using var existingClient = factory.CreateClient();
        var (existingEmail, _) = await RegisterAsync(existingClient, "Negocio existente");

        var invitationResponse = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = existingEmail });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, invitationResponse.StatusCode);
        var problemBody = await invitationResponse.Content.ReadAsStringAsync();
        Assert.Contains("ya estÃ¡ dado de alta en otro negocio", problemBody, StringComparison.OrdinalIgnoreCase);

        using var duplicateRegistrationClient = factory.CreateClient();
        var duplicateRegistration = await duplicateRegistrationClient.PostAsJsonAsync("/api/auth/register", new
        {
            email = existingEmail, password = "ValidPassword1!", displayName = "Intento", businessName = "No crear"
        });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, duplicateRegistration.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        Assert.Equal(2, await db.Tenants.CountAsync());
        Assert.Empty(await db.TenantInvitations.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Registered_account_without_active_membership_sees_and_accepts_invitation_in_panel()
    {
        await using var factory = new TestApiFactory();
        using var ownerClient = factory.CreateClient();
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Negocio con invitaciÃ³n de panel");
        await LoginAsync(ownerClient, ownerEmail, ownerPassword);

        Guid tenantId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            tenantId = await db.Tenants.Select(x => x.Id).SingleAsync();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenantId);
            var plan = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL" && x.IsPublished);
            subscription.SubscriptionPlanId = plan.Id;
            subscription.PlanCode = plan.Code;
            subscription.PlanVersion = plan.Version;
            subscription.PriceSnapshot = plan.Price;
            subscription.Currency = plan.Currency;
            subscription.BillingPeriod = plan.BillingPeriod;
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(30);
            await db.SaveChangesAsync();

            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var invitee = new ApplicationUser
            {
                Id = Guid.NewGuid(), UserName = "unassigned@example.test", Email = "unassigned@example.test",
                DisplayName = "Cuenta sin negocio", EmailConfirmed = true
            };
            var createUser = await users.CreateAsync(invitee, "AnotherPassword1!");
            Assert.True(createUser.Succeeded);
        }

        var createInvitation = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "unassigned@example.test" });
        Assert.Equal(System.Net.HttpStatusCode.OK, createInvitation.StatusCode);
        var invitation = await createInvitation.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantInvitationResult>();
        Assert.NotNull(invitation);

        using var inviteeClient = factory.CreateClient();
        await LoginAsync(inviteeClient, "unassigned@example.test", "AnotherPassword1!");
        var pending = await inviteeClient.GetFromJsonAsync<CatalogosQR.Application.Identity.PendingTenantInvitation[]>("/api/tenant/invitations/pending");
        var pendingInvitation = Assert.Single(pending!);
        Assert.Equal("Negocio con invitaciÃ³n de panel", pendingInvitation.BusinessName);

        var accepted = await inviteeClient.PostAsJsonAsync($"/api/tenant/invitations/pending/{pendingInvitation.InvitationId}/accept", new { });
        Assert.Equal(System.Net.HttpStatusCode.OK, accepted.StatusCode);
        var noLongerPending = await inviteeClient.GetFromJsonAsync<CatalogosQR.Application.Identity.PendingTenantInvitation[]>("/api/tenant/invitations/pending");
        Assert.Empty(noLongerPending!);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        var inviteeId = await verifyDb.Users.Where(u => u.Email == "unassigned@example.test").Select(u => u.Id).SingleAsync();
        var activeMemberships = await verifyDb.TenantUsers.IgnoreQueryFilters()
            .CountAsync(x => x.UserId == inviteeId && x.Status == 1);
        Assert.Equal(1, activeMemberships);
        Assert.Equal(tenantId, (await accepted.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantInvitationAccepted>())?.TenantId);
    }

    private static async Task<(string Email, string Password)> RegisterAsync(HttpClient client, string businessName)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        const string password = "ValidPassword1!";

        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password, displayName = "Cliente", businessName });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        return (email, password);
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/identity/login?useCookies=false", new { email, password });
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var token = await response.Content.ReadFromJsonAsync<LoginToken>();
        Assert.NotNull(token?.AccessToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
    }

    private sealed record LoginToken(string AccessToken);

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"catalogos-{Guid.NewGuid():N}";
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => { logging.ClearProviders(); logging.AddConsole(); });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<CatalogosQrDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<CatalogosQrDbContext>>();
                services.RemoveAll<CatalogosQrDbContext>();
                services.AddDbContext<CatalogosQrDbContext>(options => options
                    .UseInMemoryDatabase(_databaseName)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
                services.RemoveAll<IExchangeRateService>();
                services.AddSingleton<IExchangeRateService, TestExchangeRateService>();
            });
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=Test;Trusted_Connection=True;TrustServerCertificate=True");
            builder.UseSetting("PublicCatalogBaseUrl", "https://catalogosqr.test");
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var host = base.CreateHost(builder);
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            db.Database.EnsureCreated();
            if (!db.SubscriptionPlans.Any())
                db.SubscriptionPlans.AddRange(
                    new SubscriptionPlan { Id = Guid.NewGuid(), Code = "FREE", Version = 1, Name = "Gratis", IsFree = true, Price = 0, ActivationPrice = 0, CatalogLimit = 1, CategoryLimit = 1, ProductLimit = 5, IsPublished = true },
                    new SubscriptionPlan { Id = Guid.NewGuid(), Code = "PREMIUM", Version = 1, Name = "Premium", Price = 100, ActivationPrice = 500, CatalogLimit = -1, CategoryLimit = -1, ProductLimit = -1, IsPublished = true });
            if (!db.DomainRoles.Any()) db.DomainRoles.Add(new CatalogosQR.Domain.Tenancy.Role { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), Code = "OWNER", Name = "Propietario", Scope = 1, IsSystem = true });
            db.SaveChanges();
            return host;
        }

        private sealed class TestExchangeRateService : IExchangeRateService
        {
            public Task<ExchangeRateSummary> GetUsdMxnAsync(CancellationToken ct) => Task.FromResult(
                new ExchangeRateSummary("USD", "MXN", 20m, DateOnly.FromDateTime(DateTime.UtcNow), DateTime.UtcNow, "IntegrationTest", false));
        }
    }

    [Fact]
    public async Task Product_image_gallery_limits_three_and_allows_only_one_primary()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Galeria de imagenes");
        await LoginAsync(client, email, password);
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Catalogo", slug = $"img-{Guid.NewGuid():N}"[..12] });
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        var productResponse = await client.PostAsJsonAsync($"/api/catalogs/{catalog!.Id}/products", new { name = "Producto", price = 10m });
        var product = await productResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+j/loAAAAASUVORK5CYII=");

        async Task<CatalogosQR.Application.Catalogs.ImageUploadResult?> Upload(int number)
        {
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(png);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(content, "file", $"image-{number}.png");
            var response = await client.PostAsync($"/api/catalogs/products/{product!.Id}/images", form);
            Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ImageUploadResult>();
        }

        var first = await Upload(1);
        var second = await Upload(2);
        var third = await Upload(3);
        using (var form = new MultipartFormDataContent())
        {
            var content = new ByteArrayContent(png);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(content, "file", "image-4.png");
            var response = await client.PostAsync($"/api/catalogs/products/{product!.Id}/images", form);
            Assert.Equal(System.Net.HttpStatusCode.Conflict, response.StatusCode);
        }

        var primary = await client.PutAsync($"/api/catalogs/products/{product.Id}/images/{third!.Id}/primary", null);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, primary.StatusCode);
        var productDetails = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary[]>($"/api/catalogs/{catalog.Id}/products");
        var details = productDetails ?? throw new InvalidOperationException("No se devolvió el producto.");
        Assert.Equal(3, details.Single().ImageIds.Count);
        Assert.Equal(third.Id, details.Single().ImageIds[0]);
        Assert.NotEqual(first!.Id, second!.Id);
    }}

