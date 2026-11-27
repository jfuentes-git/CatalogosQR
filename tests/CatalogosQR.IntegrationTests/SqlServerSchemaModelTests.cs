using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.IntegrationTests;

public sealed class SqlServerSchemaModelTests
{
    [Fact]
    public void SqlServer_model_generates_tenant_safe_schema_and_configured_plans()
    {
        var options = new DbContextOptionsBuilder<CatalogosQrDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var db = new CatalogosQrDbContext(options, new TenantContext());
        var sql = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [Tenants]", sql);
        Assert.Contains("CREATE TABLE [SubscriptionPlans]", sql);
        Assert.Contains("CREATE TABLE [Subscriptions]", sql);
        Assert.Contains("CREATE TABLE [Payments]", sql);
        Assert.Contains("CREATE TABLE [Invoices]", sql);
        Assert.Contains("CK_Products_Price_NonNegative", sql);
        Assert.Contains("CK_Payments_Amount_Positive", sql);
        Assert.Contains("IX_Businesses_TenantId", sql);
        Assert.Contains("[FacebookUrl] nvarchar(300)", sql);
        Assert.Contains("[InstagramUrl] nvarchar(300)", sql);
        Assert.Contains("[TwitterUrl] nvarchar(300)", sql);
        Assert.Contains("[ExternalPaymentId] nvarchar(200)", sql);
        Assert.Contains("IX_Payments_Provider_ExternalPaymentId", sql);
    }
}
