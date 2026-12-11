using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
            businessName = "Café del Árbol"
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
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú", slug = $"menu-{Guid.NewGuid():N}"[..12] });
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
        Assert.Contains("CatálogosQR", qr);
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
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú", slug = $"exp-{Guid.NewGuid():N}"[..12] });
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
        var lockedEdit = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{locked.Id}", new { name = "Edición bloqueada", price = 15m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, lockedEdit.StatusCode);
        var editable = products.First(x => !x.IsReadOnly);
        var allowedEdit = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{editable.Id}", new { name = "Edición permitida", price = 15m, currency = "MXN" });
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

        var result = await RegisterAsync(adminClient, "Comercio administración");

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
        var suspend = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{receipt.SubscriptionId}/status", new { status = "Suspended", reason = "Revisión manual" });
        Assert.Equal(System.Net.HttpStatusCode.OK, suspend.StatusCode);
        await finalDb.Entry(activeSubscription).ReloadAsync();
        Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Suspended, activeSubscription.Status);

        var reenable = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{receipt.SubscriptionId}/status", new { status = "Active", reason = "Quitar suspensión" });
        Assert.Equal(System.Net.HttpStatusCode.OK, reenable.StatusCode);
        await finalDb.Entry(activeSubscription).ReloadAsync();
        Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Active, activeSubscription.Status);
        Assert.Equal(firstExpiry, activeSubscription.CurrentPeriodEndUtc);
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
        var response = await client.PostAsJsonAsync($"/api/payments/admin/{receipt.PaymentId}/review", new { approve = false, note = "No se encontró la transferencia" });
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
        var create = await firstClient.PostAsJsonAsync("/api/catalogs", new { name = "Catálogo privado", slug = $"priv-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Created, create.StatusCode);
        var catalog = await create.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);

        using var secondClient = factory.CreateClient();
        var (secondEmail, secondPassword) = await RegisterAsync(secondClient, "Negocio Dos");
        await LoginAsync(secondClient, secondEmail, secondPassword);
        var inaccessible = await secondClient.PutAsJsonAsync($"/api/catalogs/{catalog.Id}", new { name = "Intento de intrusión", description = (string?)null });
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

        var result = await RegisterAsync(client, "Taquería de prueba");

        var (email, password) = result;
        await LoginAsync(client, email, password);

        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú", slug = $"ord-{Guid.NewGuid():N}"[..12] });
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
                    StartedAtUtc = DateTime.UtcNow, Reason = "Prueba de integración"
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
                customerName = "María López", customerPhone = "5512345678", fulfillmentType = 1,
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
                customerName = "María López", customerPhone = "5512345678", fulfillmentType = 1,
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
                    customerName = "María López", customerPhone = "5512345678", fulfillmentType = 2, tableNumber = "4",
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
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú", slug = $"solo-{Guid.NewGuid():N}"[..12] });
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
        Assert.Contains("ya está dado de alta en otro negocio", problemBody, StringComparison.OrdinalIgnoreCase);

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
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Negocio con invitación de panel");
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
        Assert.Equal("Negocio con invitación de panel", pendingInvitation.BusinessName);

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
                services.AddHttpClient("MercadoPago")
                    .ConfigurePrimaryHttpMessageHandler(() => new TestMercadoPagoHandler());
            });
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=Test;Trusted_Connection=True;TrustServerCertificate=True");
            builder.UseSetting("PublicCatalogBaseUrl", "https://catalogosqr.test");
            builder.UseSetting("MercadoPago:WebhookSecret", "test_secret_123");
            builder.UseSetting("MercadoPago:AccessToken", "test_token_123");
            builder.UseSetting("MercadoPago:WebhookUrl", "https://catalogosqr.test/api/payments/webhooks/mercadopago");
            builder.UseSetting("MercadoPago:SuccessUrl", "https://catalogosqr.test/app/subscription?status=success");
            builder.UseSetting("MercadoPago:FailureUrl", "https://catalogosqr.test/app/subscription?status=failure");
            builder.UseSetting("MercadoPago:PendingUrl", "https://catalogosqr.test/app/subscription?status=pending");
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

            if (!db.SubscriptionPlans.Any(x => x.Code == "STANDARD"))
            {
                var standardId = Guid.Parse("10000000-0000-0000-0000-000000000003");
                var proId = Guid.Parse("10000000-0000-0000-0000-000000000004");
                var prem2Id = Guid.Parse("10000000-0000-0000-0000-000000000005");
                var ordersModId = Guid.Parse("30000000-0000-0000-0000-000000000002");
                var invModId = Guid.Parse("30000000-0000-0000-0000-000000000001");

                db.SubscriptionPlans.AddRange(
                    new SubscriptionPlan { Id = standardId, Code = "STANDARD", Version = 1, Name = "Estándar", IsFree = false, Price = 10, Currency = "USD", BillingPeriod = 1, CatalogLimit = 1, CategoryLimit = 10, ProductLimit = 100, UserLimit = 1, EffectiveFromUtc = DateTime.UtcNow, IsPublished = true },
                    new SubscriptionPlan { Id = proId, Code = "PROFESSIONAL", Version = 1, Name = "Profesional", IsFree = false, Price = 15, Currency = "USD", BillingPeriod = 1, CatalogLimit = 3, CategoryLimit = 20, ProductLimit = 300, UserLimit = 5, EffectiveFromUtc = DateTime.UtcNow, IsPublished = true },
                    new SubscriptionPlan { Id = prem2Id, Code = "PREMIUM", Version = 2, Name = "Premium", IsFree = false, Price = 25, Currency = "USD", BillingPeriod = 1, CatalogLimit = -1, CategoryLimit = -1, ProductLimit = -1, UserLimit = 10, EffectiveFromUtc = DateTime.UtcNow, IsPublished = true });

                if (!db.PlatformModules.Any(x => x.Id == ordersModId))
                    db.PlatformModules.Add(new PlatformModule { Id = ordersModId, Code = "ORDERS", Name = "Pedidos", IsActive = true });
                if (!db.PlatformModules.Any(x => x.Id == invModId))
                    db.PlatformModules.Add(new PlatformModule { Id = invModId, Code = "INVENTORY", Name = "Inventario", IsActive = true });

                if (!db.PlanModules.Any(x => x.SubscriptionPlanId == standardId))
                    db.PlanModules.Add(new PlanModule { SubscriptionPlanId = standardId, PlatformModuleId = ordersModId, IsAvailable = true });
                if (!db.PlanModules.Any(x => x.SubscriptionPlanId == proId))
                {
                    db.PlanModules.Add(new PlanModule { SubscriptionPlanId = proId, PlatformModuleId = ordersModId, IsAvailable = true });
                    db.PlanModules.Add(new PlanModule { SubscriptionPlanId = proId, PlatformModuleId = invModId, IsAvailable = true });
                }
                if (!db.PlanModules.Any(x => x.SubscriptionPlanId == prem2Id))
                {
                    db.PlanModules.Add(new PlanModule { SubscriptionPlanId = prem2Id, PlatformModuleId = ordersModId, IsAvailable = true });
                    db.PlanModules.Add(new PlanModule { SubscriptionPlanId = prem2Id, PlatformModuleId = invModId, IsAvailable = true });
                }
            }

            if (!db.DomainRoles.Any()) db.DomainRoles.Add(new CatalogosQR.Domain.Tenancy.Role { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), Code = "OWNER", Name = "Propietario", Scope = 1, IsSystem = true });
            db.SaveChanges();
            return host;
        }

        private sealed class TestExchangeRateService : IExchangeRateService
        {
            public Task<ExchangeRateSummary> GetUsdMxnAsync(CancellationToken ct) => Task.FromResult(
                new ExchangeRateSummary("USD", "MXN", 20m, DateOnly.FromDateTime(DateTime.UtcNow), DateTime.UtcNow, "IntegrationTest", false));
        }

        private sealed class TestMercadoPagoHandler : HttpMessageHandler
        {
            public static string? LastExternalReference { get; set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (request.Method == HttpMethod.Post && request.RequestUri?.AbsolutePath.EndsWith("/checkout/preferences") == true)
                {
                    if (request.Content != null)
                    {
                        var contentString = await request.Content.ReadAsStringAsync(cancellationToken);
                        using var doc = JsonDocument.Parse(contentString);
                        if (doc.RootElement.TryGetProperty("external_reference", out var extRef))
                        {
                            LastExternalReference = extRef.GetString();
                        }
                    }

                    var response = new HttpResponseMessage(System.Net.HttpStatusCode.Created)
                    {
                        Content = new StringContent(
                            "{\"id\":\"pref_test_123\",\"init_point\":\"https://mercadopago.test/checkout\",\"sandbox_init_point\":\"https://sandbox.mercadopago.test/checkout\",\"date_of_expiration\":\"2026-12-31T23:59:59.000Z\"}",
                            System.Text.Encoding.UTF8,
                            "application/json")
                    };
                    return response;
                }

                if (request.Method == HttpMethod.Get && request.RequestUri?.AbsolutePath.Contains("/v1/payments/") == true)
                {
                    var paymentId = request.RequestUri.AbsolutePath.Split('/').Last();
                    var extRefProp = LastExternalReference != null ? $"\"external_reference\":\"{LastExternalReference}\"," : "";
                    var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            $"{{\"id\":{paymentId},\"status\":\"approved\",\"status_detail\":\"accredited\",{extRefProp}\"transaction_amount\":200}}",
                            System.Text.Encoding.UTF8,
                            "application/json")
                    };
                    return response;
                }

                return new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
            }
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
    }

    [Fact]
    public async Task MercadoPago_checkout_validates_pricing_and_allowed_modules()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Negocio Checkout MP");
        await LoginAsync(client, email, password);

        // Intento 1: importe alterado (STANDARD cuesta 10 USD = 200 MXN a tasa 20; enviamos 50 MXN)
        var tamperedAmount = new
        {
            planCode = "STANDARD",
            modules = new[] { "ORDERS" },
            amount = 50m,
            method = 1,
            payerEmail = "cliente@example.test",
            concept = "Suscripción"
        };
        var tamperedResponse = await client.PostAsJsonAsync("/api/payments/mercadopago/checkout", tamperedAmount);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, tamperedResponse.StatusCode);

        // Intento 2: módulo no permitido para STANDARD (INVENTORY solo disponible en PROFESSIONAL y PREMIUM)
        var invalidModule = new
        {
            planCode = "STANDARD",
            modules = new[] { "INVENTORY" },
            amount = 200m,
            method = 1,
            payerEmail = "cliente@example.test",
            concept = "Suscripción"
        };
        var invalidModuleResponse = await client.PostAsJsonAsync("/api/payments/mercadopago/checkout", invalidModule);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, invalidModuleResponse.StatusCode);

        // Intento 3: válido con STANDARD y ORDERS (importe 200 MXN)
        var validPayload = new
        {
            planCode = "STANDARD",
            modules = new[] { "ORDERS" },
            amount = 200m,
            method = 1,
            payerEmail = "cliente@example.test",
            concept = "Suscripción Estándar"
        };
        var validResponse = await client.PostAsJsonAsync("/api/payments/mercadopago/checkout", validPayload);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, validResponse.StatusCode);
        var checkout = await validResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.CheckoutPaymentResult>();
        Assert.NotNull(checkout);
        Assert.Equal("https://mercadopago.test/checkout", checkout.CheckoutUrl);
        Assert.NotNull(checkout.ExternalReference);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        var payment = await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == checkout.PaymentId);
        Assert.Equal(CatalogosQR.Domain.Shared.PaymentStatus.Pending, payment.Status);
        Assert.Equal("STANDARD", payment.TargetPlanCode);
        Assert.Equal("ORDERS", payment.SelectedModules);
        Assert.Equal(10m, payment.AmountUsdSnapshot);
        Assert.Equal(20m, payment.ExchangeRateSnapshot);
        Assert.Equal(200m, payment.Amount);
    }

    [Fact]
    public async Task MercadoPago_webhook_with_valid_hmac_activates_subscription_and_modules()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Negocio Webhook MP");
        await LoginAsync(client, email, password);

        var checkoutPayload = new
        {
            planCode = "STANDARD",
            modules = new[] { "ORDERS" },
            amount = 200m,
            method = 1,
            payerEmail = "cliente@example.test",
            concept = "Suscripción Estándar"
        };
        var checkoutResponse = await client.PostAsJsonAsync("/api/payments/mercadopago/checkout", checkoutPayload);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, checkoutResponse.StatusCode);
        var checkout = await checkoutResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.CheckoutPaymentResult>();
        Assert.NotNull(checkout);

        Guid tenantId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var p = await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == checkout.PaymentId);
            tenantId = p.TenantId;
        }

        // Simular webhook de Mercado Pago
        const string secret = "test_secret_123";
        const string dataId = "8899776655";
        var requestId = Guid.NewGuid().ToString("D");
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var signature = ComputeWebhookSignature(secret, dataId, requestId, ts);

        using var webhookRequest = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhooks/mercadopago")
        {
            Content = JsonContent.Create(new
            {
                action = "payment.created",
                type = "payment",
                data = new { id = dataId }
            })
        };
        webhookRequest.Headers.Add("x-signature", signature);
        webhookRequest.Headers.Add("x-request-id", requestId);

        client.DefaultRequestHeaders.Authorization = null;
        using var webhookResponse = await client.SendAsync(webhookRequest);
        Assert.Equal(System.Net.HttpStatusCode.OK, webhookResponse.StatusCode);

        using (var verifyScope = factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var payment = await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == checkout.PaymentId);
            Assert.Equal(CatalogosQR.Domain.Shared.PaymentStatus.Approved, payment.Status);
            Assert.Equal(dataId, payment.ExternalPaymentId);

            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.TenantId == tenantId);
            Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Active, subscription.Status);
            Assert.Equal("STANDARD", subscription.PlanCode);
            Assert.NotNull(subscription.CurrentPeriodEndUtc);
            Assert.True(subscription.CurrentPeriodEndUtc > DateTime.UtcNow.AddDays(25));

            var ordersModule = await db.PlatformModules.SingleAsync(x => x.Code == "ORDERS");
            var tenantModule = await db.TenantModuleSubscriptions.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.PlatformModuleId == ordersModule.Id);
            Assert.NotNull(tenantModule);
            Assert.Equal(PlatformModuleStatus.Active, tenantModule.Status);
        }
    }

    [Fact]
    public async Task MercadoPago_webhook_with_invalid_signature_is_unauthorized()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var webhookRequest = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhooks/mercadopago")
        {
            Content = JsonContent.Create(new
            {
                action = "payment.created",
                type = "payment",
                data = new { id = "123456" }
            })
        };
        webhookRequest.Headers.Add("x-signature", "ts=123456,v1=invalidsignaturehash");
        webhookRequest.Headers.Add("x-request-id", Guid.NewGuid().ToString("D"));

        using var response = await client.SendAsync(webhookRequest);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Tenant_can_retrieve_payment_history_with_strict_isolation()
    {
        await using var factory = new TestApiFactory();
        using var client1 = factory.CreateClient();
        var (email1, password1) = await RegisterAsync(client1, "Negocio Pagos 1");
        await LoginAsync(client1, email1, password1);

        var transferPayload = new
        {
            planCode = "STANDARD",
            modules = new[] { "ORDERS" },
            amount = 200m,
            reference = "REF-TENANT-123",
            transferDateUtc = DateTime.UtcNow
        };
        var transferResponse = await client1.PostAsJsonAsync("/api/payments/bank-transfers", transferPayload);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, transferResponse.StatusCode);

        var checkoutPayload = new
        {
            planCode = "STANDARD",
            modules = new[] { "ORDERS" },
            amount = 200m,
            method = 1,
            payerEmail = "cliente1@example.test",
            concept = "Suscripción Mercado Pago"
        };
        var checkoutResponse = await client1.PostAsJsonAsync("/api/payments/mercadopago/checkout", checkoutPayload);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, checkoutResponse.StatusCode);

        var history1 = await client1.GetFromJsonAsync<CatalogosQR.Application.Payments.TenantPaymentItem[]>("/api/payments/history");
        Assert.NotNull(history1);
        Assert.Equal(2, history1.Length);
        Assert.Contains(history1, x => x.Provider == "Manual" && x.Reference == "REF-TENANT-123");
        Assert.Contains(history1, x => x.Provider == "MercadoPago" && x.TargetPlanCode == "STANDARD");

        using var client2 = factory.CreateClient();
        var (email2, password2) = await RegisterAsync(client2, "Negocio Pagos 2");
        await LoginAsync(client2, email2, password2);

        var history2 = await client2.GetFromJsonAsync<CatalogosQR.Application.Payments.TenantPaymentItem[]>("/api/payments/history");
        Assert.NotNull(history2);
        Assert.Empty(history2);
    }

    [Fact]
    public async Task Business_profile_can_be_retrieved_and_updated_by_owner()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Panadería El Sol");
        await LoginAsync(client, email, password);

        var initial = await client.GetFromJsonAsync<CatalogosQR.Application.Orders.BusinessContactSummary>("/api/business/contact");
        Assert.NotNull(initial);
        Assert.Equal("Panadería El Sol", initial.BusinessName);
        Assert.Equal("panaderia-el-sol", initial.Slug);
        Assert.Equal("America/Mexico_City", initial.TimeZoneId);
        Assert.Equal("MXN", initial.DefaultCurrency);
        Assert.Null(initial.WhatsAppNumber);
        Assert.Null(initial.Description);

        var updatePayload = new
        {
            businessName = "Panadería y Pastelería El Sol",
            whatsAppNumber = "5215598765432",
            description = "Panadería artesanal con más de 20 años de tradición"
        };
        var updateResponse = await client.PutAsJsonAsync("/api/business/contact", updatePayload);
        Assert.Equal(System.Net.HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.BusinessContactSummary>();
        Assert.NotNull(updated);
        Assert.Equal("Panadería y Pastelería El Sol", updated.BusinessName);
        Assert.Equal("5215598765432", updated.WhatsAppNumber);
        Assert.Equal("Panadería artesanal con más de 20 años de tradición", updated.Description);
        Assert.Equal("panaderia-el-sol", updated.Slug);

        var persisted = await client.GetFromJsonAsync<CatalogosQR.Application.Orders.BusinessContactSummary>("/api/business/contact");
        Assert.NotNull(persisted);
        Assert.Equal("Panadería y Pastelería El Sol", persisted.BusinessName);
        Assert.Equal("5215598765432", persisted.WhatsAppNumber);
        Assert.Equal("Panadería artesanal con más de 20 años de tradición", persisted.Description);
    }

    [Fact]
    public async Task Cashier_module_is_available_only_on_professional_and_premium_and_tenant_can_toggle_allowed_modules()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Cafetería Plan");
        await LoginAsync(client, email, password);

        var plans = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.PublicPlanSummary[]>("/api/plans/public");
        Assert.NotNull(plans);
        Assert.DoesNotContain("CASHIER", plans.Single(p => p.Code == "STANDARD").AvailableModules);
        Assert.Contains("CASHIER", plans.Single(p => p.Code == "PROFESSIONAL").AvailableModules);
        Assert.Contains("CASHIER", plans.Single(p => p.Code == "PREMIUM").AvailableModules);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var standard = await db.SubscriptionPlans.SingleAsync(x => x.Code == "STANDARD");
            subscription.SubscriptionPlanId = standard.Id;
            subscription.PlanCode = standard.Code;
            subscription.PlanVersion = standard.Version;
            subscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            subscription.StartedAtUtc = DateTime.UtcNow;
            subscription.CurrentPeriodStartUtc = DateTime.UtcNow;
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            await db.SaveChangesAsync();
        }

        var forbiddenToggle = await client.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS", "CASHIER" } });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, forbiddenToggle.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var professional = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL");
            subscription.SubscriptionPlanId = professional.Id;
            subscription.PlanCode = professional.Code;
            subscription.PlanVersion = professional.Version;
            await db.SaveChangesAsync();
        }

        var enableAll = await client.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS", "INVENTORY", "CASHIER" } });
        Assert.Equal(System.Net.HttpStatusCode.OK, enableAll.StatusCode);
        var enabledModules = await enableAll.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.TenantModuleSummary[]>();
        Assert.Contains(enabledModules!, m => m.ModuleCode == "CASHIER" && m.IsAvailable && m.IsIncludedInPlan);

        var disableCashier = await client.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS", "INVENTORY" } });
        Assert.Equal(System.Net.HttpStatusCode.OK, disableCashier.StatusCode);
        var afterDisable = await disableCashier.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.TenantModuleSummary[]>();
        Assert.Contains(afterDisable!, m => m.ModuleCode == "CASHIER" && !m.IsAvailable && m.IsIncludedInPlan);

        var blockedCashier = await client.GetAsync("/api/cashier/orders");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, blockedCashier.StatusCode);
    }

    [Fact]
    public async Task Cashier_records_payment_calculates_change_prevents_double_payment_and_computes_daily_cut()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Taquería Caja");
        await LoginAsync(client, email, password);

        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Caja", slug = $"caja-{Guid.NewGuid():N}"[..12] });
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        var productResponse = await client.PostAsJsonAsync($"/api/catalogs/{catalog!.Id}/products", new { name = "Orden Tacos", price = 116m, currency = "MXN" });
        var product = await productResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var subscription = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var professional = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL");
            subscription.SubscriptionPlanId = professional.Id;
            subscription.PlanCode = professional.Code;
            subscription.PlanVersion = professional.Version;
            subscription.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            subscription.StartedAtUtc = DateTime.UtcNow;
            subscription.CurrentPeriodStartUtc = DateTime.UtcNow;
            subscription.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            await db.SaveChangesAsync();
        }

        await client.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS", "CASHIER" } });

        client.DefaultRequestHeaders.Authorization = null;
        async Task<Guid> CreateOrderAsync(string customer, int fulfillmentType, string? table)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
            {
                Content = JsonContent.Create(new
                {
                    customerName = customer,
                    customerPhone = "5512345678",
                    fulfillmentType,
                    tableNumber = table,
                    items = new[] { new { productId = product!.Id, quantity = 1m } }
                })
            };
            req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var res = await client.SendAsync(req);
            Assert.Equal(System.Net.HttpStatusCode.Accepted, res.StatusCode);
            var receipt = await res.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
            return receipt!.Id;
        }

        var order1Id = await CreateOrderAsync("Juan Mesa 2", 2, "2");
        var order2Id = await CreateOrderAsync("Ana Recoger", 1, null);

        await LoginAsync(client, email, password);

        var unpaid = await client.GetFromJsonAsync<CatalogosQR.Application.Cashier.CashierOrderSummary[]>("/api/cashier/orders?paymentStatus=0");
        Assert.NotNull(unpaid);
        Assert.Equal(2, unpaid.Length);

        var payBeforeDelivered = await client.PostAsJsonAsync($"/api/cashier/orders/{order1Id}/pay", new { method = 0, amountReceived = 200m });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, payBeforeDelivered.StatusCode);

        foreach (var id in new[] { order1Id, order2Id })
        {
            foreach (var action in new[] { "accept", "prepare", "ready", "deliver" })
                Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/orders/{id}/{action}", new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode);
        }

        var insufficient = await client.PostAsJsonAsync($"/api/cashier/orders/{order1Id}/pay", new { method = 0, amountReceived = 50m });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, insufficient.StatusCode);

        var payCash = await client.PostAsJsonAsync($"/api/cashier/orders/{order1Id}/pay", new { method = 0, amountReceived = 200m, note = "Pago completo" });
        Assert.Equal(System.Net.HttpStatusCode.OK, payCash.StatusCode);
        var paid1 = await payCash.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashierOrderSummary>();
        Assert.NotNull(paid1);
        Assert.Equal("Paid", paid1.PaymentStatus);
        Assert.Equal(84m, paid1.Payment!.ChangeGiven);

        var doublePay = await client.PostAsJsonAsync($"/api/cashier/orders/{order1Id}/pay", new { method = 0, amountReceived = 116m });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, doublePay.StatusCode);

        var payCard = await client.PostAsJsonAsync($"/api/cashier/orders/{order2Id}/pay", new { method = 1, amountReceived = 116m, reference = "AUTH-4421" });
        Assert.Equal(System.Net.HttpStatusCode.OK, payCard.StatusCode);

        var cut = await client.GetFromJsonAsync<CatalogosQR.Application.Cashier.DailyCashCutSummary>("/api/cashier/daily-cut");
        Assert.NotNull(cut);
        Assert.Equal(2, cut.PaidOrdersCount);
        Assert.Equal(0, cut.UnpaidOrdersCount);
        Assert.Equal(232m, cut.TotalPaidAmount);
        Assert.Equal(200m, cut.SubtotalWithoutTax);
        Assert.Equal(32m, cut.Tax16Included);
        Assert.Equal(116m, cut.NetCashInDrawer);

        using var otherClient = factory.CreateClient();
        var (email2, password2) = await RegisterAsync(otherClient, "Otro Negocio Caja");
        await LoginAsync(otherClient, email2, password2);
        var otherOrders = await otherClient.GetAsync("/api/cashier/orders");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, otherOrders.StatusCode);
    }

    [Fact]
    public async Task Product_sku_autogenerates_and_enforces_uniqueness_across_active_and_archived_products()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "American Food SKU");
        await LoginAsync(client, email, password);

        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú", slug = $"sku-{Guid.NewGuid():N}"[..12] });
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();

        var nextSku = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.NextSkuSummary>("/api/catalogs/next-sku");
        Assert.NotNull(nextSku);
        Assert.Equal("PROD-00000001", nextSku.Sku);

        var p1Res = await client.PostAsJsonAsync($"/api/catalogs/{catalog!.Id}/products", new { name = "Burger 1", price = 100m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Created, p1Res.StatusCode);
        var p1 = await p1Res.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        Assert.Equal("PROD-00000001", p1!.Sku);

        var nextSku2 = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.NextSkuSummary>("/api/catalogs/next-sku");
        Assert.Equal("PROD-00000002", nextSku2!.Sku);

        var p2Res = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Burger 2", sku = "CUSTOM-01", price = 120m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Created, p2Res.StatusCode);
        var p2 = await p2Res.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();

        // Archive p1 and verify duplicate SKU still blocked
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/catalogs/{catalog.Id}/products/{p1.Id}")).StatusCode);

        var dupCreate = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Burger 3", sku = "PROD-00000001", price = 130m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, dupCreate.StatusCode);

        var dupUpdate = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{p2!.Id}", new { name = "Burger 2", sku = "prod-00000001", price = 120m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, dupUpdate.StatusCode);

        var validUpdate = await client.PutAsJsonAsync($"/api/catalogs/{catalog.Id}/products/{p2.Id}", new { name = "Burger 2", sku = "CUSTOM-02", price = 120m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.OK, validUpdate.StatusCode);
    }

    [Fact]
    public async Task Unpublish_catalog_sets_draft_and_public_endpoint_returns_inactive_with_active_alternatives_and_contact()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Bistró Temporal");
        await LoginAsync(client, email, password);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var sub = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var premium = await db.SubscriptionPlans.Where(x => x.Code == "PREMIUM").OrderByDescending(x => x.Version).FirstAsync();
            sub.SubscriptionPlanId = premium.Id;
            sub.PlanCode = premium.Code;
            sub.PlanVersion = premium.Version;
            sub.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            sub.StartedAtUtc = DateTime.UtcNow;
            sub.CurrentPeriodStartUtc = DateTime.UtcNow;
            sub.CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1);
            await db.SaveChangesAsync();
        }

        await client.PutAsJsonAsync("/api/business/contact", new { whatsAppNumber = "5215511223344", facebookUrl = "bistrotemporal" });

        var cat1 = await (await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Principal", slug = $"main-{Guid.NewGuid():N}"[..12] })).Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        var cat2 = await (await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Invierno", slug = $"win-{Guid.NewGuid():N}"[..12] })).Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();

        await client.PostAsync($"/api/catalogs/{cat1!.Id}/publish", null);
        await client.PostAsync($"/api/catalogs/{cat2!.Id}/publish", null);

        var unpubRes = await client.PostAsync($"/api/catalogs/{cat2.Id}/unpublish", null);
        Assert.Equal(System.Net.HttpStatusCode.OK, unpubRes.StatusCode);
        var unpub = await unpubRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.Equal("Draft", unpub!.Status);

        client.DefaultRequestHeaders.Authorization = null;
        var publicRes = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{cat2.Slug}");
        Assert.NotNull(publicRes);
        Assert.False(publicRes.IsActive);
        Assert.Equal("Bistró Temporal", publicRes.BusinessName);
        Assert.Equal("5215511223344", publicRes.WhatsAppNumber);
        Assert.NotNull(publicRes.AlternativeCatalogs);
        Assert.Contains(publicRes.AlternativeCatalogs!, a => a.Slug == cat1.Slug && a.Name == "Menú Principal");
    }

    [Fact]
    public async Task Team_roles_and_module_permissions_enforce_owner_only_and_custom_role_access()
    {
        await using var factory = new TestApiFactory();
        using var ownerClient = factory.CreateClient();
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Restaurante RBAC");
        await LoginAsync(ownerClient, ownerEmail, ownerPassword);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var sub = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var pro = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL" && x.IsPublished);
            sub.SubscriptionPlanId = pro.Id;
            sub.PlanCode = pro.Code;
            sub.PlanVersion = pro.Version;
            sub.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            sub.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(30);
            await db.SaveChangesAsync();
        }

        // Habilitar ORDERS y CASHIER en el tenant
        var saveModules = await ownerClient.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS", "CASHIER" } });
        Assert.Equal(System.Net.HttpStatusCode.OK, saveModules.StatusCode);

        // Perfil y cambio de contraseña del Owner
        var profile = await ownerClient.GetFromJsonAsync<CatalogosQR.Application.Identity.UserProfileSummary>("/api/profile/me");
        Assert.NotNull(profile);
        Assert.True(profile!.IsOwner);
        Assert.Equal("OWNER", profile.RoleCode);

        var updatedProfileRes = await ownerClient.PutAsJsonAsync("/api/profile/me", new { displayName = "Carlos Dueño", phoneNumber = "5512345678", jobTitle = "Propietario" });
        Assert.Equal(System.Net.HttpStatusCode.OK, updatedProfileRes.StatusCode);
        var updatedProfile = await updatedProfileRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.UserProfileSummary>();
        Assert.Equal("Propietario", updatedProfile!.JobTitle);

        var changePwdRes = await ownerClient.PostAsJsonAsync("/api/profile/change-password", new { currentPassword = ownerPassword, newPassword = "NewValidPassword2!" });
        Assert.Equal(System.Net.HttpStatusCode.NoContent, changePwdRes.StatusCode);
        await LoginAsync(ownerClient, ownerEmail, "NewValidPassword2!");

        // Crear rol personalizado Cajero solo con ORDERS y CASHIER
        var roleRes = await ownerClient.PostAsJsonAsync("/api/team/roles", new { name = "Cajero", moduleCodes = new[] { "ORDERS", "CASHIER" } });
        Assert.Equal(System.Net.HttpStatusCode.OK, roleRes.StatusCode);
        var cajeroRole = await roleRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantRoleSummary>();
        Assert.NotNull(cajeroRole);
        Assert.Contains("ORDERS", cajeroRole!.ModuleCodes);
        Assert.Contains("CASHIER", cajeroRole.ModuleCodes);
        Assert.DoesNotContain("CATALOGS", cajeroRole.ModuleCodes);

        // Invitar usuario con rol Cajero
        var invRes = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "cajero@example.test", roleId = cajeroRole.RoleId });
        Assert.Equal(System.Net.HttpStatusCode.OK, invRes.StatusCode);
        var inv = await invRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantInvitationResult>();

        using var cashierClient = factory.CreateClient();
        var acceptRes = await cashierClient.PostAsJsonAsync("/api/tenant/invitations/accept", new
        {
            token = inv!.Token,
            email = "cajero@example.test",
            displayName = "Ana Cajera",
            password = "CashierPassword1!"
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, acceptRes.StatusCode);
        await LoginAsync(cashierClient, "cajero@example.test", "CashierPassword1!");

        // Permisos por módulo del rol Cajero
        Assert.Equal(System.Net.HttpStatusCode.OK, (await cashierClient.GetAsync("/api/orders")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await cashierClient.GetAsync("/api/cashier/orders")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.GetAsync("/api/catalogs")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.GetAsync("/api/inventory/items")).StatusCode);

        // Restricciones exclusivas de Owner
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.GetAsync("/api/team")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.GetAsync("/api/payments/history")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.GetAsync("/api/subscriptions/history")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS" } })).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await cashierClient.PutAsJsonAsync("/api/business/contact", new { whatsAppNumber = "5215500000000" })).StatusCode);

        // Lectura permitida de suscripción y módulos actuales para AppShell
        Assert.Equal(System.Net.HttpStatusCode.OK, (await cashierClient.GetAsync("/api/subscriptions/current")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await cashierClient.GetAsync("/api/modules/current")).StatusCode);

        // No se puede eliminar un rol que tiene usuarios asignados
        var delRoleRes = await ownerClient.DeleteAsync($"/api/team/roles/{cajeroRole.RoleId}");
        Assert.Equal(System.Net.HttpStatusCode.Conflict, delRoleRes.StatusCode);
    }

    [Fact]
    public async Task Team_deactivation_blocks_login_and_ownership_transfer_swaps_roles()
    {
        await using var factory = new TestApiFactory();
        using var ownerClient = factory.CreateClient();
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Cafetería Equipo");
        await LoginAsync(ownerClient, ownerEmail, ownerPassword);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var sub = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var pro = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL" && x.IsPublished);
            sub.SubscriptionPlanId = pro.Id;
            sub.PlanCode = pro.Code;
            sub.PlanVersion = pro.Version;
            sub.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            sub.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(30);
            await db.SaveChangesAsync();
        }

        var invRes = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "miembro@example.test" });
        var inv = await invRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantInvitationResult>();

        using var memberClient = factory.CreateClient();
        await memberClient.PostAsJsonAsync("/api/tenant/invitations/accept", new
        {
            token = inv!.Token,
            email = "miembro@example.test",
            displayName = "Luis Miembro",
            password = "MemberPassword1!"
        });

        var overview = await ownerClient.GetFromJsonAsync<CatalogosQR.Application.Identity.TeamOverviewResponse>("/api/team");
        Assert.NotNull(overview);
        Assert.Equal(2, overview!.Seats.ActiveUsers);
        Assert.Equal(3, overview.Seats.AvailableSeats);

        var ownerMember = overview.Members.Single(m => m.IsOwner);
        var otherMember = overview.Members.Single(m => !m.IsOwner);

        // No se puede desactivar al administrador actual
        var deactivateOwner = await ownerClient.PutAsJsonAsync($"/api/team/members/{ownerMember.UserId}/status", new { isActive = false });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, deactivateOwner.StatusCode);

        // Desactivar miembro y verificar que su login sea bloqueado con 403
        var deactivateMember = await ownerClient.PutAsJsonAsync($"/api/team/members/{otherMember.UserId}/status", new { isActive = false });
        Assert.Equal(System.Net.HttpStatusCode.OK, deactivateMember.StatusCode);

        var blockedLogin = await memberClient.PostAsJsonAsync("/api/identity/login?useCookies=false", new { email = "miembro@example.test", password = "MemberPassword1!" });
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, blockedLogin.StatusCode);

        // Reactivar miembro y transferir administración
        var reactivateMember = await ownerClient.PutAsJsonAsync($"/api/team/members/{otherMember.UserId}/status", new { isActive = true });
        Assert.Equal(System.Net.HttpStatusCode.OK, reactivateMember.StatusCode);

        var transfer = await ownerClient.PostAsJsonAsync("/api/team/transfer-ownership", new { targetUserId = otherMember.UserId });
        Assert.Equal(System.Net.HttpStatusCode.NoContent, transfer.StatusCode);

        // El dueño anterior ya no puede entrar a /api/team
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await ownerClient.GetAsync("/api/team")).StatusCode);

        // El nuevo administrador sí entra y ve al anterior como General
        await LoginAsync(memberClient, "miembro@example.test", "MemberPassword1!");
        var newOverview = await memberClient.GetFromJsonAsync<CatalogosQR.Application.Identity.TeamOverviewResponse>("/api/team");
        Assert.NotNull(newOverview);
        Assert.True(newOverview!.Members.Single(m => m.UserId == otherMember.UserId).IsOwner);
        Assert.False(newOverview.Members.Single(m => m.UserId == ownerMember.UserId).IsOwner);
    }

    [Fact]
    public async Task Cashier_sessions_support_independent_cuts_reopen_handover_and_prevent_duplicate_payments()
    {
        await using var factory = new TestApiFactory();
        using var ownerClient = factory.CreateClient();
        var (ownerEmail, ownerPassword) = await RegisterAsync(ownerClient, "Taquería Caja POS");
        await LoginAsync(ownerClient, ownerEmail, ownerPassword);

        // Activar plan PROFESSIONAL + módulos ORDERS y CASHIER
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var sub = await db.Subscriptions.IgnoreQueryFilters().SingleAsync();
            var pro = await db.SubscriptionPlans.SingleAsync(x => x.Code == "PROFESSIONAL" && x.IsPublished);
            sub.SubscriptionPlanId = pro.Id;
            sub.PlanCode = pro.Code;
            sub.PlanVersion = pro.Version;
            sub.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            sub.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(30);
            await db.SaveChangesAsync();
        }
        var enableModules = await ownerClient.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "ORDERS", "CASHIER" } });
        Assert.Equal(System.Net.HttpStatusCode.OK, enableModules.StatusCode);

        // Crear catálogo, producto y 2 pedidos en estado Ready (Pickup)
        var catRes = await ownerClient.PostAsJsonAsync("/api/catalogs", new { name = "Menú POS", slug = $"pos-{Guid.NewGuid():N}"[..12] });
        var catalog = await catRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        var prodRes = await ownerClient.PostAsJsonAsync($"/api/catalogs/{catalog!.Id}/products", new { name = "Orden Tacos", price = 100.00m, categoryId = (Guid?)null });
        var product = await prodRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        Assert.Equal(System.Net.HttpStatusCode.OK, (await ownerClient.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);

        using var publicClient = factory.CreateClient();
        var req1 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
        {
            Content = JsonContent.Create(new { customerName = "Cliente 1", customerPhone = "5215511111111", fulfillmentType = 1, items = new[] { new { productId = product!.Id, quantity = 1 } } })
        };
        req1.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var res1 = await publicClient.SendAsync(req1);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, res1.StatusCode);
        var order1 = await res1.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();

        var req2 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{catalog.Slug}/orders")
        {
            Content = JsonContent.Create(new { customerName = "Cliente 2", customerPhone = "5215522222222", fulfillmentType = 1, items = new[] { new { productId = product.Id, quantity = 1.5m } } })
        };
        req2.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var res2 = await publicClient.SendAsync(req2);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, res2.StatusCode);
        var order2 = await res2.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();

        foreach (var oid in new[] { order1!.Id, order2!.Id })
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, (await ownerClient.PostAsJsonAsync($"/api/orders/{oid}/accept", new { })).StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.OK, (await ownerClient.PostAsJsonAsync($"/api/orders/{oid}/prepare", new { })).StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.OK, (await ownerClient.PostAsJsonAsync($"/api/orders/{oid}/ready", new { })).StatusCode);
        }

        // 1. Cobrar pedido 1 ($100 efectivo) y prevenir doble cobro
        var pay1 = await ownerClient.PostAsJsonAsync($"/api/cashier/orders/{order1.Id}/pay", new { method = 0, amountReceived = 100m, registerCode = "CAJA-1" });
        Assert.Equal(System.Net.HttpStatusCode.OK, pay1.StatusCode);

        var dupPay1 = await ownerClient.PostAsJsonAsync($"/api/cashier/orders/{order1.Id}/pay", new { method = 0, amountReceived = 100m, registerCode = "CAJA-1" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, dupPay1.StatusCode);

        // 2. Generar Corte #1 -> la caja queda cerrada y bloquea nuevos cobros (simula cancelar apertura)
        var cut1Res = await ownerClient.PostAsJsonAsync("/api/cashier/daily-cut/close", new { registerCode = "CAJA-1", initialFloat = 50m, countedCash = 150m, note = "Corte 1" });
        Assert.Equal(System.Net.HttpStatusCode.OK, cut1Res.StatusCode);
        var cut1 = await cut1Res.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashRegisterCutSummary>();
        Assert.NotNull(cut1);
        Assert.Equal(1, cut1!.PaidOrdersCount);
        Assert.Equal(100m, cut1.TotalPaidAmount);
        Assert.Equal(0m, cut1.CashDifference);

        var blockedPay2 = await ownerClient.PostAsJsonAsync($"/api/cashier/orders/{order2.Id}/pay", new { method = 1, amountReceived = 150m, registerCode = "CAJA-1" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, blockedPay2.StatusCode);

        // 3. Invitar a un segundo cajero y abrir nueva sesión vinculada al Corte #1
        var invRes = await ownerClient.PostAsJsonAsync("/api/tenant/invitations", new { email = "cajero2@example.test" });
        var inv = await invRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Identity.TenantInvitationResult>();
        using var cashier2Client = factory.CreateClient();
        await cashier2Client.PostAsJsonAsync("/api/tenant/invitations/accept", new { token = inv!.Token, email = "cajero2@example.test", displayName = "Carlos Cajero", password = "MemberPassword1!" });
        await LoginAsync(cashier2Client, "cajero2@example.test", "MemberPassword1!");

        var openRes = await ownerClient.PostAsJsonAsync("/api/cashier/sessions/open", new { registerCode = "CAJA-1", initialFloat = 200m, note = "Pedido tardío" });
        Assert.Equal(System.Net.HttpStatusCode.OK, openRes.StatusCode);
        var session2 = await openRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashRegisterCutSummary>();
        Assert.NotNull(session2);
        Assert.Equal("Open", session2!.Status);
        Assert.Equal(cut1.Id, session2.PreviousCutId);

        // 4. Segundo cajero NO puede abrir otra sesión ni cobrar sin entrega de responsabilidad
        var dupOpen = await cashier2Client.PostAsJsonAsync("/api/cashier/sessions/open", new { registerCode = "CAJA-1", initialFloat = 100m });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, dupOpen.StatusCode);

        var blockedByOther = await cashier2Client.PostAsJsonAsync($"/api/cashier/orders/{order2.Id}/pay", new { method = 1, amountReceived = 150m, registerCode = "CAJA-1" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, blockedByOther.StatusCode);

        // 5. Entrega de responsabilidad con arqueo rápido -> segundo cajero continúa la misma sesión, cobra pedido 2 ($150 tarjeta) y cierra Corte #2
        var handover = await cashier2Client.PostAsJsonAsync($"/api/cashier/sessions/{session2.Id}/handover", new { countedCash = 185m, note = "Relevo de turno" });
        Assert.Equal(System.Net.HttpStatusCode.OK, handover.StatusCode);
        var handedSession = await handover.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashRegisterCutSummary>();
        Assert.NotNull(handedSession);
        Assert.Equal(200m, handedSession!.HandoverExpectedCash);
        Assert.Equal(185m, handedSession.HandoverCountedCash);
        Assert.Equal(-15m, handedSession.HandoverCashDifference);

        var pay2 = await cashier2Client.PostAsJsonAsync($"/api/cashier/orders/{order2.Id}/pay", new { method = 1, amountReceived = 150m, registerCode = "CAJA-1" });
        Assert.Equal(System.Net.HttpStatusCode.OK, pay2.StatusCode);

        var cut2Res = await cashier2Client.PostAsJsonAsync("/api/cashier/daily-cut/close", new { registerCode = "CAJA-1", initialFloat = 200m, countedCash = 200m, note = "Corte 2" });
        Assert.Equal(System.Net.HttpStatusCode.OK, cut2Res.StatusCode);
        var cut2 = await cut2Res.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashRegisterCutSummary>();
        Assert.NotNull(cut2);
        Assert.Equal(1, cut2!.PaidOrdersCount);
        Assert.Equal(150m, cut2.TotalPaidAmount);
        Assert.Equal(cut1.Id, cut2.PreviousCutId);

        // 6. Reporte consolidado del día suma ambos cortes sin duplicar ventas ni pagos
        var consolidated = await ownerClient.GetFromJsonAsync<CatalogosQR.Application.Cashier.DailyCashCutSummary>("/api/cashier/daily-cut?registerCode=CAJA-1");
        Assert.NotNull(consolidated);
        Assert.True(consolidated!.IsRegisterClosed);
        Assert.Equal(2, consolidated.PaidOrdersCount);
        Assert.Equal(250m, consolidated.TotalPaidAmount);
        Assert.Equal(2, consolidated.CutsHistory?.Count);

        // 7. Cuota de cajas físicas en plan PROFESSIONAL (máx. 2 cajas)
        var regOv1 = await ownerClient.GetFromJsonAsync<CatalogosQR.Application.Cashier.CashRegistersOverview>("/api/cashier/registers");
        Assert.NotNull(regOv1);
        Assert.Equal(2, regOv1!.RegisterLimit);
        Assert.Equal(1, regOv1.ActiveRegisters);
        Assert.Equal(1, regOv1.AvailableRegisters);

        var createReg2 = await ownerClient.PostAsJsonAsync("/api/cashier/registers", new { name = "Barra" });
        Assert.Equal(System.Net.HttpStatusCode.OK, createReg2.StatusCode);

        var createReg3Blocked = await ownerClient.PostAsJsonAsync("/api/cashier/registers", new { name = "Terraza" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, createReg3Blocked.StatusCode);
    }

    [Fact]
    public async Task Help_center_public_visitor_sees_only_public_docs_and_cannot_access_private_or_admin_docs()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var accessResponse = await client.GetAsync("/api/help/access");
        Assert.Equal(System.Net.HttpStatusCode.OK, accessResponse.StatusCode);

        var profile = await accessResponse.Content.ReadFromJsonAsync<CatalogosQR.Api.Controllers.HelpAccessProfileDto>();
        Assert.NotNull(profile);
        Assert.False(profile!.IsAuthenticated);
        Assert.False(profile.IsOwner);
        Assert.False(profile.IsPlatformAdmin);
        Assert.Empty(profile.AdminArticles);
        Assert.Contains("cuenta-y-acceso", profile.AllowedArticleIds);
        Assert.Contains("catalogos-y-productos", profile.AllowedArticleIds);
        Assert.Contains("productos-y-categorias", profile.AllowedArticleIds);
        Assert.Contains("pedidos-y-catalogo-publico", profile.AllowedArticleIds);
        Assert.Contains("planes-pagos-y-gracia", profile.AllowedArticleIds);
        Assert.DoesNotContain("equipo-y-roles", profile.AllowedArticleIds);
        Assert.DoesNotContain("administracion-plataforma", profile.AllowedArticleIds);

        var publicCheck = await client.GetAsync("/api/help/articles/productos-y-categorias/access");
        Assert.Equal(System.Net.HttpStatusCode.OK, publicCheck.StatusCode);

        var privateCheck = await client.GetAsync("/api/help/articles/equipo-y-roles/access");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, privateCheck.StatusCode);

        var adminEndpoint = await client.GetAsync("/api/help/admin-articles");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, adminEndpoint.StatusCode);
    }

    [Fact]
    public async Task Help_center_protects_admin_docs_from_regular_owner_and_allows_superadmin()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var email = $"{Guid.NewGuid():N}@example.test";
        const string password = "ValidPassword1!";
        var reg = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password,
            displayName = "Propietario Ayuda",
            businessName = "Restaurante Ayuda"
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, reg.StatusCode);

        var login = await client.PostAsJsonAsync("/api/identity/login", new { email, password });
        Assert.Equal(System.Net.HttpStatusCode.OK, login.StatusCode);
        using var loginDoc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = loginDoc.RootElement.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var ownerAccess = await client.GetFromJsonAsync<CatalogosQR.Api.Controllers.HelpAccessProfileDto>("/api/help/access");
        Assert.NotNull(ownerAccess);
        Assert.True(ownerAccess!.IsAuthenticated);
        Assert.True(ownerAccess.IsOwner);
        Assert.False(ownerAccess.IsPlatformAdmin);
        Assert.Empty(ownerAccess.AdminArticles);
        Assert.Contains("equipo-y-roles", ownerAccess.AllowedArticleIds);
        Assert.DoesNotContain("administracion-plataforma", ownerAccess.AllowedArticleIds);

        var ownerAdminEndpoint = await client.GetAsync("/api/help/admin-articles");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, ownerAdminEndpoint.StatusCode);

        var ownerAdminArticle = await client.GetAsync("/api/help/articles/administracion-plataforma/access");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, ownerAdminArticle.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var user = await db.Users.SingleAsync(u => u.Email == email);
            user.IsPlatformAdmin = true;
            await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = null;
        var adminLogin = await client.PostAsJsonAsync("/api/identity/login", new { email, password });
        Assert.Equal(System.Net.HttpStatusCode.OK, adminLogin.StatusCode);
        using var adminLoginDoc = JsonDocument.Parse(await adminLogin.Content.ReadAsStringAsync());
        var adminToken = adminLoginDoc.RootElement.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var adminAccess = await client.GetFromJsonAsync<CatalogosQR.Api.Controllers.HelpAccessProfileDto>("/api/help/access");
        Assert.NotNull(adminAccess);
        Assert.True(adminAccess!.IsPlatformAdmin);
        Assert.NotEmpty(adminAccess.AdminArticles);
        Assert.Contains("administracion-plataforma", adminAccess.AllowedArticleIds);

        var adminEndpoint = await client.GetAsync("/api/help/admin-articles");
        Assert.Equal(System.Net.HttpStatusCode.OK, adminEndpoint.StatusCode);
    }

    [Fact]
    public async Task Password_recovery_generates_reset_link_updates_password_and_allows_login_with_new_password()
    {
        var capturedEmails = new List<(string To, string Subject, string Html, string Text)>();
        await using var factory = new TestApiFactory();
        await using var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<CatalogosQR.Application.Identity.IEmailSenderService>();
                services.AddSingleton<CatalogosQR.Application.Identity.IEmailSenderService>(
                    new CapturingEmailSender(capturedEmails));
            });
        });

        using var client = customFactory.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        const string oldPassword = "OldValidPassword1!";
        const string newPassword = "NewValidPassword2!";

        var reg = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = oldPassword,
            displayName = "Usuario Reset",
            businessName = "Cocina Reset"
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, reg.StatusCode);

        var forgotRes = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
        Assert.Equal(System.Net.HttpStatusCode.OK, forgotRes.StatusCode);
        Assert.Single(capturedEmails);
        Assert.Equal(email, capturedEmails[0].To);

        var match = System.Text.RegularExpressions.Regex.Match(
            capturedEmails[0].Text,
            @"/reset-password\?email=[^&\s]+&token=([^\s]+)");
        Assert.True(match.Success, "El correo debe contener el enlace /reset-password con token.");
        var token = Uri.UnescapeDataString(match.Groups[1].Value);

        var resetRes = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, token, newPassword });
        Assert.Equal(System.Net.HttpStatusCode.OK, resetRes.StatusCode);

        var oldLogin = await client.PostAsJsonAsync("/api/identity/login", new { email, password = oldPassword });
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await client.PostAsJsonAsync("/api/identity/login", new { email, password = newPassword });
        Assert.Equal(System.Net.HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task Rls_and_tenant_write_guard_enforce_strict_multi_tenant_isolation()
    {
        await using var factory = new TestApiFactory();
        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();

        const string pwd = "ValidPassword1!";
        var emailA = $"tenantA_{Guid.NewGuid():N}@example.test";
        var emailB = $"tenantB_{Guid.NewGuid():N}@example.test";

        Assert.Equal(System.Net.HttpStatusCode.Created, (await clientA.PostAsJsonAsync("/api/auth/register", new { email = emailA, password = pwd, displayName = "Owner A", businessName = "Negocio A" })).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Created, (await clientB.PostAsJsonAsync("/api/auth/register", new { email = emailB, password = pwd, displayName = "Owner B", businessName = "Negocio B" })).StatusCode);

        var tokenA = JsonDocument.Parse(await (await clientA.PostAsJsonAsync("/api/identity/login", new { email = emailA, password = pwd })).Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString()!;
        var tokenB = JsonDocument.Parse(await (await clientB.PostAsJsonAsync("/api/identity/login", new { email = emailB, password = pwd })).Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString()!;
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);

        // Activar módulo CUSTOMERS en ambos negocios (incluido en plan FREE)
        Assert.Equal(System.Net.HttpStatusCode.OK, (await clientA.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "CUSTOMERS" } })).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await clientB.PutAsJsonAsync("/api/modules/current", new { enabledModuleCodes = new[] { "CUSTOMERS" } })).StatusCode);

        // Negocio A crea un cliente
        var createRes = await clientA.PostAsJsonAsync("/api/customers", new { name = "Cliente Secreto A", phone = "5511223344", email = "a@cliente.test" });
        Assert.Equal(System.Net.HttpStatusCode.OK, createRes.StatusCode);
        var customerA = await createRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Customers.CustomerSummary>();
        Assert.NotNull(customerA);

        // Negocio B NO puede ver ni modificar el cliente de Negocio A
        var overviewB = await clientB.GetFromJsonAsync<CatalogosQR.Application.Customers.CustomersOverviewResponse>("/api/customers");
        Assert.NotNull(overviewB);
        Assert.DoesNotContain(overviewB!.Items, c => c.Id == customerA!.Id);

        var crossUpdate = await clientB.PutAsJsonAsync($"/api/customers/{customerA!.Id}", new { name = "Hack", phone = "5599887766" });
        Assert.Equal(System.Net.HttpStatusCode.NotFound, crossUpdate.StatusCode);

        // Verificar salvaguarda de escritura en CatalogosQrDbContext (bloqueo de escritura cruzada y TenantId vacío)
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<CatalogosQR.Infrastructure.Tenancy.TenantContext>();
        var businesses = await db.Businesses.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        Assert.True(businesses.Count >= 2);
        var bizA = businesses.First(b => b.Name == "Negocio A");
        var bizB = businesses.First(b => b.Name == "Negocio B");

        typeof(CatalogosQR.Infrastructure.Tenancy.TenantContext).GetProperty(nameof(CatalogosQR.Infrastructure.Tenancy.TenantContext.TenantId))!.SetValue(tenantCtx, bizB.TenantId);
        typeof(CatalogosQR.Infrastructure.Tenancy.TenantContext).GetProperty(nameof(CatalogosQR.Infrastructure.Tenancy.TenantContext.BypassRls))!.SetValue(tenantCtx, false);

        db.Customers.Add(new Customer
        {
            TenantId = bizA.TenantId,
            BusinessId = bizA.Id,
            Name = "Intento Cruzado",
            Phone = "5500001111",
            NormalizedPhone = "5500001111"
        });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        db.Customers.Add(new Customer
        {
            TenantId = Guid.Empty,
            BusinessId = bizB.Id,
            Name = "Sin Tenant",
            Phone = "5500002222",
            NormalizedPhone = "5500002222"
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Superadmin_can_suspend_and_reenable_active_subscription()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Negocio Suspendible");
        await LoginAsync(client, email, password);

        Guid subscriptionId;
        DateTime originalExpiry;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var sub = await db.Subscriptions.IgnoreQueryFilters().OrderByDescending(x => x.CreatedAtUtc).FirstAsync();
            sub.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Active;
            sub.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(25);
            await db.SaveChangesAsync();
            subscriptionId = sub.Id;
            originalExpiry = sub.CurrentPeriodEndUtc.Value;

            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(email);
            user!.IsPlatformAdmin = true;
            await manager.UpdateAsync(user);
        }

        using var adminClient = factory.CreateClient();
        await LoginAsync(adminClient, email, password);

        var suspend = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{subscriptionId}/status", new { status = "Suspended", reason = "Revisión" });
        Assert.Equal(System.Net.HttpStatusCode.OK, suspend.StatusCode);

        var reenable = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{subscriptionId}/status", new { status = "Active", reason = "Quitar suspensión" });
        Assert.Equal(System.Net.HttpStatusCode.OK, reenable.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var updated = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(x => x.Id == subscriptionId);
            Assert.Equal(CatalogosQR.Domain.Shared.SubscriptionStatus.Active, updated.Status);
            Assert.Equal(originalExpiry, updated.CurrentPeriodEndUtc);

            // Expired suspended subscription must not be manually re-enabled
            updated.Status = CatalogosQR.Domain.Shared.SubscriptionStatus.Suspended;
            updated.CurrentPeriodEndUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }

        var blockedExpired = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{subscriptionId}/status", new { status = "Active", reason = "Intento vencido" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, blockedExpired.StatusCode);
    }

    [Fact]
    public async Task Master_products_catalog_price_override_reserved_stock_and_raw_materials_flow()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Taquería Maestra");
        await LoginAsync(client, email, password);

        // Promover a Premium con módulos activos (ORDERS, INVENTORY, CASHIER)
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(email);
            user!.IsPlatformAdmin = true;
            await manager.UpdateAsync(user);
            var tenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == user.Id).Select(x => x.TenantId).FirstAsync();
            var modules = await db.PlatformModules.AsNoTracking().ToListAsync();
            foreach (var m in modules)
            {
                db.TenantModuleSubscriptions.Add(new TenantModuleSubscription
                {
                    TenantId = tenantId, PlatformModuleId = m.Id, Status = PlatformModuleStatus.Active, StartedAtUtc = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync();
        }
        await LoginAsync(client, email, password);

        // 1. Crear 2 catálogos: Local y Delivery
        var localCatRes = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Local", slug = "taq-local" });
        localCatRes.EnsureSuccessStatusCode();
        var localCat = await localCatRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();

        var deliveryCatRes = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Delivery", slug = "taq-delivery" });
        deliveryCatRes.EnsureSuccessStatusCode();
        var deliveryCat = await deliveryCatRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();

        await client.PostAsync($"/api/catalogs/{localCat!.Id}/publish", null);
        await client.PostAsync($"/api/catalogs/{deliveryCat!.Id}/publish", null);

        // Crear producto en catálogo sin categoría debe rechazarse con 409 Conflict
        var prodWithoutCatRes = await client.PostAsJsonAsync($"/api/catalogs/{localCat.Id}/products", new { name = "Taco al pastor", price = 25m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, prodWithoutCatRes.StatusCode);

        var localCategoryRes = await client.PostAsJsonAsync($"/api/catalogs/{localCat.Id}/categories", new { name = "Tacos Local", sortOrder = 0 });
        localCategoryRes.EnsureSuccessStatusCode();
        var localCategory = await localCategoryRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CategorySummary>();

        // Crear producto maestro en Local ($25) y vincularlo a Delivery con PriceOverride = $32
        var prodRes = await client.PostAsJsonAsync($"/api/catalogs/{localCat.Id}/products", new { name = "Taco al pastor", price = 25m, currency = "MXN", categoryId = localCategory!.Id });
        prodRes.EnsureSuccessStatusCode();
        var product = await prodRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();

        // Editar producto en catálogo sin categoría debe rechazarse con 409 Conflict
        var editWithoutCatRes = await client.PutAsJsonAsync($"/api/catalogs/{localCat.Id}/products/{product!.Id}", new { name = "Taco al pastor", price = 25m, currency = "MXN" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, editWithoutCatRes.StatusCode);

        // Subir 1 imagen al producto y comprobar que no se puede eliminar la última imagen (409 Conflict)
        var tinyPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");
        using (var imgForm = new MultipartFormDataContent())
        {
            var fileContent = new ByteArrayContent(tinyPng);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            imgForm.Add(fileContent, "file", "taco.png");
            var uploadRes = await client.PostAsync($"/api/catalogs/products/{product.Id}/images", imgForm);
            uploadRes.EnsureSuccessStatusCode();
            var uploadedImg = await uploadRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ImageUploadResult>();
            var deleteOnlyImgRes = await client.DeleteAsync($"/api/catalogs/products/{product.Id}/images/{uploadedImg!.Id}");
            Assert.Equal(System.Net.HttpStatusCode.Conflict, deleteOnlyImgRes.StatusCode);
        }

        // Intentar crear otro producto con el mismo nombre (distintas mayúsculas/espacios) debe rechazarse con 409 Conflict
        var dupProdRes = await client.PostAsJsonAsync($"/api/catalogs/{localCat.Id}/products", new { name = "  taco  al   pastor ", price = 30m, currency = "MXN", categoryId = localCategory.Id });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, dupProdRes.StatusCode);

        // Vincular producto a Delivery sin categoría debe rechazarse con 409 Conflict
        var linkWithoutCatRes = await client.PostAsJsonAsync($"/api/catalogs/{deliveryCat.Id}/products/link", new { productId = product!.Id, priceOverride = 32m, sortOrder = 1 });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, linkWithoutCatRes.StatusCode);

        var deliveryCategoryRes = await client.PostAsJsonAsync($"/api/catalogs/{deliveryCat.Id}/categories", new { name = "Tacos Delivery", sortOrder = 0 });
        deliveryCategoryRes.EnsureSuccessStatusCode();
        var deliveryCategory = await deliveryCategoryRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CategorySummary>();

        // Vincular con precio regular <= precio final debe rechazarse con 409 Conflict
        var badRegPriceRes = await client.PostAsJsonAsync($"/api/catalogs/{deliveryCat.Id}/products/link", new { productId = product!.Id, categoryId = deliveryCategory!.Id, priceOverride = 32m, regularPrice = 32m, sortOrder = 1 });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, badRegPriceRes.StatusCode);

        var linkRes = await client.PostAsJsonAsync($"/api/catalogs/{deliveryCat.Id}/products/link", new { productId = product!.Id, categoryId = deliveryCategory!.Id, priceOverride = 32m, regularPrice = 40m, sortOrder = 1 });
        linkRes.EnsureSuccessStatusCode();

        var masterList = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.MasterProductListResponse>("/api/products");
        Assert.NotNull(masterList);
        Assert.Single(masterList!.Items);
        Assert.Equal(2, masterList.Items[0].Catalogs.Count);

        var pubDelivery = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{deliveryCat.Slug}");
        Assert.NotNull(pubDelivery);
        Assert.Equal(32m, pubDelivery!.Products[0].Price);
        Assert.Equal(40m, pubDelivery.Products[0].RegularPrice);

        var pubLocal = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{localCat.Slug}");
        Assert.Null(pubLocal!.Products[0].RegularPrice);

        // 2. Configurar inventario (Físico = 10) y activar ControlStockEnabled
        var cfgRes = await client.PutAsJsonAsync($"/api/inventory/products/{product.Id}", new { unitCode = "pza", initialQuantity = 10m, reorderLevel = 2m });
        cfgRes.EnsureSuccessStatusCode();
        var ctrlRes = await client.PutAsJsonAsync("/api/inventory/settings/control-stock", new { enabled = true });
        ctrlRes.EnsureSuccessStatusCode();

        // Levantar pedido en Delivery (3 x $32 = $96)
        using var orderReq = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{deliveryCat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Carlos Ruiz",
                customerPhone = "5512345678",
                fulfillmentType = 1, // Pickup (permite cobro anticipado en Ready)
                items = new[] { new { productId = product.Id, quantity = 3m } }
            })
        };
        orderReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var orderRes = await client.SendAsync(orderReq);
        orderRes.EnsureSuccessStatusCode();
        var receipt = await orderRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        Assert.Equal(96m, receipt!.Subtotal);

        // Aceptar pedido -> Físico 10, Reservado 3, Disponible 7
        var acceptRes = await client.PostAsJsonAsync($"/api/orders/{receipt.Id}/accept", new { note = "Aceptado" });
        acceptRes.EnsureSuccessStatusCode();
        var acceptedOrder = await acceptRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.OrderSummary>();
        Assert.True(acceptedOrder!.HasReservedStock);

        var invAfterAccept = await client.GetFromJsonAsync<CatalogosQR.Application.Inventory.InventoryItemSummary[]>("/api/inventory/items");
        Assert.Equal(10m, invAfterAccept![0].QuantityOnHand);
        Assert.Equal(3m, invAfterAccept[0].QuantityReserved);
        Assert.Equal(7m, invAfterAccept[0].QuantityAvailable);

        // Avanzar a Preparing -> Ready y cobrar anticipadamente en Caja -> sigue Reservado = 3, Físico = 10
        (await client.PostAsJsonAsync($"/api/orders/{receipt.Id}/prepare", new { })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/api/orders/{receipt.Id}/ready", new { })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/api/cashier/orders/{receipt.Id}/pay", new { method = 0, amountReceived = 100m })).EnsureSuccessStatusCode();

        var invAfterPay = await client.GetFromJsonAsync<CatalogosQR.Application.Inventory.InventoryItemSummary[]>("/api/inventory/items");
        Assert.Equal(10m, invAfterPay![0].QuantityOnHand);
        Assert.Equal(3m, invAfterPay[0].QuantityReserved);
        Assert.Equal(7m, invAfterPay[0].QuantityAvailable);

        // Entregar -> Salida física definitiva: Físico 7, Reservado 0, Disponible 7
        (await client.PostAsJsonAsync($"/api/orders/{receipt.Id}/deliver", new { })).EnsureSuccessStatusCode();
        var invAfterDeliver = await client.GetFromJsonAsync<CatalogosQR.Application.Inventory.InventoryItemSummary[]>("/api/inventory/items");
        Assert.Equal(7m, invAfterDeliver![0].QuantityOnHand);
        Assert.Equal(0m, invAfterDeliver[0].QuantityReserved);
        Assert.Equal(7m, invAfterDeliver[0].QuantityAvailable);

        // Segundo pedido de 2 piezas: Aceptar -> Cancelar antes de entregar -> libera reserva (Físico 7, Reservado 0, Disponible 7)
        using var orderReq2 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{localCat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Ana López",
                customerPhone = "5598765432",
                fulfillmentType = 1,
                items = new[] { new { productId = product.Id, quantity = 2m } }
            })
        };
        orderReq2.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var receipt2 = await (await client.SendAsync(orderReq2)).Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        (await client.PostAsJsonAsync($"/api/orders/{receipt2!.Id}/accept", new { })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/api/orders/{receipt2.Id}/cancel", new { note = "Cliente canceló" })).EnsureSuccessStatusCode();

        var invAfterCancel = await client.GetFromJsonAsync<CatalogosQR.Application.Inventory.InventoryItemSummary[]>("/api/inventory/items");
        Assert.Equal(7m, invAfterCancel![0].QuantityOnHand);
        Assert.Equal(0m, invAfterCancel[0].QuantityReserved);
        Assert.Equal(7m, invAfterCancel[0].QuantityAvailable);

        // 3. Materia prima independiente: alta, salida a producción y compra
        var rmCreate = await client.PostAsJsonAsync("/api/raw-materials", new
        {
            name = "Carne al pastor",
            category = "Carnes",
            unitCode = "kg",
            initialQuantity = 15m,
            reorderLevel = 5m,
            unitCost = 140m,
            currency = "MXN"
        });
        rmCreate.EnsureSuccessStatusCode();
        var rm = await rmCreate.Content.ReadFromJsonAsync<CatalogosQR.Application.Inventory.RawMaterialSummary>();
        Assert.Equal(15m, rm!.QuantityOnHand);

        (await client.PostAsJsonAsync($"/api/raw-materials/{rm.Id}/movements", new { movementType = 1, quantity = 3m, note = "Cocina turno mañana" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/api/raw-materials/{rm.Id}/movements", new { movementType = 0, quantity = 5m, unitCost = 145m, note = "Compra proveedor" })).EnsureSuccessStatusCode();

        var rmList = await client.GetFromJsonAsync<CatalogosQR.Application.Inventory.RawMaterialListResponse>("/api/raw-materials");
        Assert.NotNull(rmList);
        Assert.Single(rmList!.Items);
        Assert.Equal(17m, rmList.Items[0].QuantityOnHand);
        Assert.Equal(145m, rmList.Items[0].UnitCost);
    }

    [Fact]
    public async Task Delivery_tariff_modes_enforce_server_side_calculation_and_map_coordinates()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Pizzería Tarifas");
        await LoginAsync(client, email, password);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(email);
            user!.IsPlatformAdmin = true;
            await manager.UpdateAsync(user);
            var tenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == user.Id).Select(x => x.TenantId).FirstAsync();
            var ordersModule = await db.PlatformModules.AsNoTracking().SingleAsync(x => x.Code == "ORDERS");
            db.TenantModuleSubscriptions.Add(new TenantModuleSubscription
            {
                TenantId = tenantId, PlatformModuleId = ordersModule.Id, Status = PlatformModuleStatus.Active, StartedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        await LoginAsync(client, email, password);

        var catRes = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Pizza", slug = "pizza-tarifas" });
        catRes.EnsureSuccessStatusCode();
        var cat = await catRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        await client.PostAsync($"/api/catalogs/{cat!.Id}/publish", null);

        var catgRes = await client.PostAsJsonAsync($"/api/catalogs/{cat.Id}/categories", new { name = "Pizzas", sortOrder = 0 });
        catgRes.EnsureSuccessStatusCode();
        var catg = await catgRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CategorySummary>();

        var prodRes = await client.PostAsJsonAsync($"/api/catalogs/{cat.Id}/products", new { name = "Pizza Pepperoni", price = 150m, currency = "MXN", categoryId = catg!.Id });
        prodRes.EnsureSuccessStatusCode();
        var prod = await prodRes.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();

        // Modo 1: IncludeDeliveryFeeInOrders = false -> ignora deliveryFee enviado por cliente (cobra $0 de envío)
        using (var req1 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{cat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Luis",
                customerPhone = "5511223344",
                fulfillmentType = 0, // Delivery
                deliveryAddress = "Av. Reforma 100",
                deliveryFee = 99m,
                items = new[] { new { productId = prod!.Id, quantity = 1m } }
            })
        })
        {
            req1.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var res1 = await client.SendAsync(req1);
            res1.EnsureSuccessStatusCode();
            var r1 = await res1.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
            Assert.Equal(0m, r1!.DeliveryFee);
            Assert.Equal(150m, r1.Subtotal);
        }

        // Modo 2: Tarifa base fija ($35) sin cálculo automático -> la dirección sigue siendo obligatoria y aplica $35 sin exigir pin en mapa
        var fixedRes = await client.PutAsJsonAsync("/api/business/contact/delivery-tariffs", new
        {
            includeDeliveryFeeInOrders = true,
            autoCalculateDeliveryFee = false,
            deliveryBaseFee = 35m
        });
        fixedRes.EnsureSuccessStatusCode();

        using (var req2NoAddr = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{cat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Ana",
                customerPhone = "5511223355",
                fulfillmentType = 0, // Delivery sin dirección -> debe rechazarse (400)
                items = new[] { new { productId = prod!.Id, quantity = 1m } }
            })
        })
        {
            req2NoAddr.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var res2NoAddr = await client.SendAsync(req2NoAddr);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, res2NoAddr.StatusCode);
        }

        using (var req2 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{cat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Ana",
                customerPhone = "5511223355",
                fulfillmentType = 0, // Delivery con dirección sin pin en mapa -> aplica $35
                deliveryAddress = "Calle Juárez 45, Centro",
                items = new[] { new { productId = prod!.Id, quantity = 1m } }
            })
        })
        {
            req2.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var res2 = await client.SendAsync(req2);
            res2.EnsureSuccessStatusCode();
            var r2 = await res2.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
            Assert.Equal(35m, r2!.DeliveryFee);
            Assert.Equal(185m, r2.Subtotal);
            Assert.Null(r2.DeliveryDistanceKm);
        }

        // Modo 3: Automático sin coordenadas del negocio -> 409 Conflict
        var badAutoRes = await client.PutAsJsonAsync("/api/business/contact/delivery-tariffs", new
        {
            includeDeliveryFeeInOrders = true,
            autoCalculateDeliveryFee = true,
            deliveryBaseFee = 20m,
            deliveryFeePerKm = 10m
        });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, badAutoRes.StatusCode);

        // Guardar modo automático CON ubicación del negocio (Zócalo CDMX)
        var autoRes = await client.PutAsJsonAsync("/api/business/contact/delivery-tariffs", new
        {
            includeDeliveryFeeInOrders = true,
            autoCalculateDeliveryFee = true,
            deliveryBaseFee = 20m,
            deliveryFeePerKm = 10m,
            latitude = 19.432608m,
            longitude = -99.133209m
        });
        autoRes.EnsureSuccessStatusCode();

        var pubCat = await client.GetFromJsonAsync<CatalogosQR.Application.Catalogs.PublicCatalog>($"/api/public/catalogs/{cat.Slug}");
        Assert.NotNull(pubCat?.DeliveryTariff);
        Assert.True(pubCat!.DeliveryTariff!.IncludeDeliveryFeeInOrders);
        Assert.True(pubCat.DeliveryTariff.AutoCalculateDeliveryFee);
        Assert.Equal(20m, pubCat.DeliveryTariff.DeliveryBaseFee);
        Assert.Equal(10m, pubCat.DeliveryTariff.DeliveryFeePerKm);

        // En modo automático, pedir a domicilio SIN coordenadas en mapa -> 409 Conflict
        using (var req3NoCoords = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{cat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Pedro",
                customerPhone = "5511223366",
                fulfillmentType = 0,
                deliveryAddress = "Calle sin pin 123",
                items = new[] { new { productId = prod!.Id, quantity = 1m } }
            })
        })
        {
            req3NoCoords.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var res3NoCoords = await client.SendAsync(req3NoCoords);
            Assert.Equal(System.Net.HttpStatusCode.Conflict, res3NoCoords.StatusCode);
        }

        // En modo automático CON coordenadas (~3.00 km al norte) -> calcula km y suma 20 + km*10 al subtotal
        using (var req3 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{cat.Slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Pedro",
                customerPhone = "5511223366",
                fulfillmentType = 0,
                deliveryAddress = "Av. Insurgentes Norte 300",
                customerLatitude = 19.459608m,
                customerLongitude = -99.133209m,
                items = new[] { new { productId = prod!.Id, quantity = 1m } }
            })
        })
        {
            req3.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var res3 = await client.SendAsync(req3);
            res3.EnsureSuccessStatusCode();
            var r3 = await res3.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
            Assert.NotNull(r3!.DeliveryDistanceKm);
            Assert.InRange(r3.DeliveryDistanceKm!.Value, 2.9m, 3.1m);
            var expectedFee = Math.Round(20m + r3.DeliveryDistanceKm.Value * 10m, 2, MidpointRounding.AwayFromZero);
            Assert.Equal(expectedFee, r3.DeliveryFee);
            Assert.Equal(150m + expectedFee, r3.Subtotal);
        }
    }

    [Fact]
    public async Task Cashier_allows_prepayment_from_pending_confirmation_for_all_fulfillment_types_and_blocks_reject_after_payment()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Café Anticipo");
        await LoginAsync(client, email, password);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(email);
            user!.IsPlatformAdmin = true;
            await manager.UpdateAsync(user);
            var tenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == user.Id).Select(x => x.TenantId).FirstAsync();
            var modules = await db.PlatformModules.AsNoTracking().Where(x => x.Code == "ORDERS" || x.Code == "CASHIER").ToListAsync();
            foreach (var mod in modules)
            {
                if (!await db.TenantModuleSubscriptions.IgnoreQueryFilters().AnyAsync(x => x.TenantId == tenantId && x.PlatformModuleId == mod.Id))
                {
                    db.TenantModuleSubscriptions.Add(new TenantModuleSubscription
                    {
                        TenantId = tenantId,
                        PlatformModuleId = mod.Id,
                        Status = PlatformModuleStatus.Active,
                        StartedAtUtc = DateTime.UtcNow
                    });
                }
            }
            await db.SaveChangesAsync();
        }
        await LoginAsync(client, email, password);

        var slug = $"anticipo-{Guid.NewGuid():N}"[..16];
        var catalog = await (await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú Anticipo", slug }))
            .Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        var category = await (await client.PostAsJsonAsync($"/api/catalogs/{catalog!.Id}/categories", new { name = "Bebidas" }))
            .Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CategorySummary>();
        var product = await (await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Latte", price = 65m, currency = "MXN", categoryId = category!.Id }))
            .Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
        await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null);

        // 1. DineIn order in PendingConfirmation can be paid immediately
        CatalogosQR.Application.Orders.PublicOrderReceipt? dineInOrder;
        using (var req1 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Sofía Mesa",
                customerPhone = "5551112233",
                fulfillmentType = 2,
                tableNumber = "Mesa 5",
                items = new[] { new { productId = product!.Id, quantity = 1m } }
            })
        })
        {
            req1.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var dineInResp = await client.SendAsync(req1);
            Assert.Equal(System.Net.HttpStatusCode.Accepted, dineInResp.StatusCode);
            dineInOrder = await dineInResp.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        }

        var payWithoutSessionResp = await client.PostAsJsonAsync($"/api/cashier/orders/{dineInOrder!.Id}/pay", new
        {
            paymentMethod = 0,
            amountReceived = 100m,
            registerCode = "CAJA-1"
        });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, payWithoutSessionResp.StatusCode);

        var openSessionResp = await client.PostAsJsonAsync("/api/cashier/sessions/open", new
        {
            registerCode = "CAJA-1",
            initialFloat = 100m,
            note = "Apertura para cobro anticipado"
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, openSessionResp.StatusCode);

        var payResp = await client.PostAsJsonAsync($"/api/cashier/orders/{dineInOrder.Id}/pay", new
        {
            paymentMethod = 0,
            amountReceived = 100m,
            registerCode = "CAJA-1"
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, payResp.StatusCode);

        // 2. Paid PendingConfirmation order cannot be rejected, only canceled
        var rejectResp = await client.PostAsJsonAsync($"/api/orders/{dineInOrder.Id}/reject", new { note = "Intento rechazo" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, rejectResp.StatusCode);

        var cancelResp = await client.PostAsJsonAsync($"/api/orders/{dineInOrder.Id}/cancel", new { note = "Cancelación con reembolso" });
        Assert.Equal(System.Net.HttpStatusCode.OK, cancelResp.StatusCode);

        // 3. Rejected order cannot be paid
        CatalogosQR.Application.Orders.PublicOrderReceipt? deliveryOrder;
        using (var req2 = new HttpRequestMessage(HttpMethod.Post, $"/api/public/catalogs/{slug}/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Carlos Domicilio",
                customerPhone = "5559998877",
                fulfillmentType = 0,
                deliveryAddress = "Calle 1 #10",
                items = new[] { new { productId = product.Id, quantity = 1m } }
            })
        })
        {
            req2.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var deliveryResp = await client.SendAsync(req2);
            deliveryOrder = await deliveryResp.Content.ReadFromJsonAsync<CatalogosQR.Application.Orders.PublicOrderReceipt>();
        }

        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/orders/{deliveryOrder!.Id}/reject", new { note = "Sin cobertura" })).StatusCode);

        var payRejectedResp = await client.PostAsJsonAsync($"/api/cashier/orders/{deliveryOrder.Id}/pay", new
        {
            paymentMethod = 0,
            amountReceived = 100m,
            registerCode = "CAJA-1"
        });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, payRejectedResp.StatusCode);
    }

    [Fact]
    public async Task Cashier_movements_and_blind_cut_compute_drawer_balance_and_reject_overdraft()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Café Movimientos");
        await LoginAsync(client, email, password);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();
            var manager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var user = await manager.FindByEmailAsync(email);
            user!.IsPlatformAdmin = true;
            await manager.UpdateAsync(user);
            var tenantId = await db.TenantUsers.IgnoreQueryFilters().Where(x => x.UserId == user.Id).Select(x => x.TenantId).FirstAsync();
            var cashierMod = await db.PlatformModules.AsNoTracking().SingleAsync(x => x.Code == "CASHIER");
            db.TenantModuleSubscriptions.Add(new TenantModuleSubscription
            {
                TenantId = tenantId,
                PlatformModuleId = cashierMod.Id,
                Status = PlatformModuleStatus.Active,
                StartedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        await LoginAsync(client, email, password);

        var openResp = await client.PostAsJsonAsync("/api/cashier/sessions/open", new { registerCode = "CAJA-1", initialFloat = 500m });
        Assert.Equal(System.Net.HttpStatusCode.OK, openResp.StatusCode);
        var session = await openResp.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashRegisterCutSummary>();

        // 1. Entrada de $200
        var inResp = await client.PostAsJsonAsync($"/api/cashier/sessions/{session!.Id}/movements", new
        {
            movementType = 1,
            amount = 200m,
            reason = "Cambio / Morraya",
            note = "Billetes de 20"
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, inResp.StatusCode);

        // 2. Retiro mayor al disponible (700) debe fallar con 409 Conflict
        var overdraftResp = await client.PostAsJsonAsync($"/api/cashier/sessions/{session.Id}/movements", new
        {
            movementType = 2,
            amount = 800m,
            reason = "Pago a proveedor"
        });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, overdraftResp.StatusCode);

        // 3. Retiro válido de $150
        var outResp = await client.PostAsJsonAsync($"/api/cashier/sessions/{session.Id}/movements", new
        {
            movementType = 2,
            amount = 150m,
            reason = "Pago a proveedor",
            note = "Hielo"
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, outResp.StatusCode);

        // 4. Cierre de corte (500 + 0 + 200 - 150 = 550 esperado; contado 540 => -10 diferencia)
        var closeResp = await client.PostAsJsonAsync("/api/cashier/daily-cut/close", new
        {
            registerCode = "CAJA-1",
            initialFloat = 500m,
            countedCash = 540m,
            note = "Arqueo ciego"
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, closeResp.StatusCode);
        var closed = await closeResp.Content.ReadFromJsonAsync<CatalogosQR.Application.Cashier.CashRegisterCutSummary>();
        Assert.Equal(200m, closed!.CashInTotal);
        Assert.Equal(150m, closed.CashOutTotal);
        Assert.Equal(550m, closed.ExpectedCash);
        Assert.Equal(540m, closed.CountedCash);
        Assert.Equal(-10m, closed.CashDifference);
        Assert.Equal(2, closed.Movements?.Count);
    }

    private sealed class CapturingEmailSender(List<(string To, string Subject, string Html, string Text)> sink)
        : CatalogosQR.Application.Identity.IEmailSenderService
    {
        public bool IsConfigured => true;

        public Task SendAsync(string toEmail, string subject, string htmlBody, string textBody, CancellationToken cancellationToken)
        {
            sink.Add((toEmail, subject, htmlBody, textBody));
            return Task.CompletedTask;
        }
    }

    private static string ComputeWebhookSignature(string secret, string dataId, string requestId, string ts)
    {
        var manifest = $"id:{dataId};request-id:{requestId};ts:{ts};";
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest));
        var v1 = Convert.ToHexString(hash).ToLowerInvariant();
        return $"ts={ts},v1={v1}";
    }
}

