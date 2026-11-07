using CatalogosQR.Domain.Commerce;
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
        var (email, password) = await RegisterAsync(client, "Mi Tienda");
        await LoginAsync(client, email, password);
        var currentSubscription = await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionSummary>("/api/subscriptions/current");
        Assert.NotNull(currentSubscription);
        Assert.Equal("FREE", currentSubscription.PlanCode);
        Assert.Single(await client.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.SubscriptionHistoryItem[]>("/api/subscriptions/history") ?? []);
        var catalogResponse = await client.PostAsJsonAsync("/api/catalogs", new { name = "Menú", slug = $"menu-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Created, catalogResponse.StatusCode);
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.CatalogSummary>();
        Assert.NotNull(catalog);

        var overCatalog = await client.PostAsJsonAsync("/api/catalogs", new { name = "Segundo", slug = $"seg-{Guid.NewGuid():N}"[..12] });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, overCatalog.StatusCode);
        var category = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/categories", new { name = "Bebidas" });
        Assert.Equal(System.Net.HttpStatusCode.Created, category.StatusCode);
        var overCategory = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/categories", new { name = "Comida" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, overCategory.StatusCode);

        Guid firstProductId = Guid.Empty;
        for (var i = 1; i <= 3; i++)
        {
            var productResponse = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = $"Producto {i}", price = 20.00m, categoryId = (Guid?)null });
            Assert.True(productResponse.StatusCode == System.Net.HttpStatusCode.Created, await productResponse.Content.ReadAsStringAsync());
            var product = await productResponse.Content.ReadFromJsonAsync<CatalogosQR.Application.Catalogs.ProductSummary>();
            if (i == 1) firstProductId = product!.Id;
        }
        var overProduct = await client.PostAsJsonAsync($"/api/catalogs/{catalog.Id}/products", new { name = "Producto 4", price = 20.00m });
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

        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsync($"/api/catalogs/{catalog.Id}/publish", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        var publicCatalog = await client.GetAsync($"/api/public/catalogs/{catalog.Slug}");
        Assert.Equal(System.Net.HttpStatusCode.OK, publicCatalog.StatusCode);
        var publicImage = await client.GetAsync(image.Url);
        Assert.Equal(System.Net.HttpStatusCode.OK, publicImage.StatusCode);
        Assert.Equal("image/png", publicImage.Content.Headers.ContentType?.MediaType);
        var qr = await client.GetStringAsync($"/api/public/catalogs/{catalog.Slug}/qr.svg");
        Assert.Contains("CatálogosQR", qr);
    }

    [Fact]
    public async Task Submitted_transfer_does_not_activate_premium_until_admin_review()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var (email, password) = await RegisterAsync(client, "Comercio");
        await LoginAsync(client, email, password);
        var submitted = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { amount = 600m, reference = "REF-123", transferDateUtc = DateTime.UtcNow });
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
        var (adminEmail, adminPassword) = await RegisterAsync(adminClient, "Comercio administración");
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
        var renewalSubmission = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { amount = 100m, reference = "REF-RENEW-1", transferDateUtc = DateTime.UtcNow });
        Assert.Equal(System.Net.HttpStatusCode.Accepted, renewalSubmission.StatusCode);
        var renewalReceipt = await renewalSubmission.Content.ReadFromJsonAsync<CatalogosQR.Application.Payments.PaymentReceipt>();
        Assert.NotNull(renewalReceipt);
        Assert.Equal(receipt.SubscriptionId, renewalReceipt.SubscriptionId);
        var renewalReview = await adminClient.PostAsJsonAsync($"/api/payments/admin/{renewalReceipt.PaymentId}/review", new { approve = true, note = "Mensualidad conciliada" });
        Assert.Equal(System.Net.HttpStatusCode.OK, renewalReview.StatusCode);
        await finalDb.Entry(activeSubscription).ReloadAsync();
        Assert.True(activeSubscription.CurrentPeriodEndUtc > firstExpiry);
        var adminSubscriptions = await adminClient.GetFromJsonAsync<CatalogosQR.Application.Subscriptions.AdminSubscriptionItem[]>("/api/admin/subscriptions");
        Assert.Contains(adminSubscriptions!, x => x.Id == receipt.SubscriptionId);
        var suspend = await adminClient.PutAsJsonAsync($"/api/admin/subscriptions/{receipt.SubscriptionId}/status", new { status = "Suspended", reason = "Revisión manual" });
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
        var submitted = await client.PostAsJsonAsync("/api/payments/bank-transfers", new { amount = 600m, reference = "REF-REJECT", transferDateUtc = DateTime.UtcNow });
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
                    new SubscriptionPlan { Id = Guid.NewGuid(), Code = "FREE", Version = 1, Name = "Gratis", IsFree = true, Price = 0, ActivationPrice = 0, CatalogLimit = 1, CategoryLimit = 1, ProductLimit = 3, IsPublished = true },
                    new SubscriptionPlan { Id = Guid.NewGuid(), Code = "PREMIUM", Version = 1, Name = "Premium", Price = 100, ActivationPrice = 500, CatalogLimit = -1, CategoryLimit = -1, ProductLimit = -1, IsPublished = true });
            if (!db.DomainRoles.Any()) db.DomainRoles.Add(new CatalogosQR.Domain.Tenancy.Role { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), Code = "OWNER", Name = "Propietario", Scope = 1, IsSystem = true });
            db.SaveChanges();
            return host;
        }
    }
}
