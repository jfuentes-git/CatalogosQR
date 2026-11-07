using CatalogosQR.Domain.Catalog;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Tenancy;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Persistence;

public sealed class CatalogosQrDbContext(
    DbContextOptions<CatalogosQrDbContext> options,
    ITenantContext tenantContext) : IdentityDbContext<ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
    public DbSet<Role> DomainRoles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Catalog> Catalogs => Set<Catalog>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<QrConfiguration> QrConfigurations => Set<QrConfiguration>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<SubscriptionHistory> SubscriptionHistory => Set<SubscriptionHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentReference> PaymentReferences => Set<PaymentReference>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();
    public DbSet<BillingProfile> BillingProfiles => Set<BillingProfile>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceEvent> InvoiceEvents => Set<InvoiceEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<ApplicationUser>(x => { x.ToTable("Users"); x.Property(u => u.DisplayName).HasMaxLength(160); });
        b.Entity<Microsoft.AspNetCore.Identity.IdentityRole<Guid>>().ToTable("IdentityRoles");
        b.Entity<Tenant>(x =>
        {
            x.ToTable("Tenants"); x.HasKey(t => t.Id); x.HasAlternateKey(t => new { t.Id });
            x.Property(t => t.Key).HasMaxLength(80).IsRequired(); x.HasIndex(t => t.Key).IsUnique(); x.Property(t => t.RowVersion).IsRowVersion();
        });
        b.Entity<Business>(x =>
        {
            x.ToTable("Businesses"); x.HasKey(v => v.Id); x.HasAlternateKey(v => new { v.TenantId, v.Id });
            x.HasIndex(v => v.TenantId).IsUnique(); x.HasIndex(v => v.Slug).IsUnique();
            x.Property(v => v.Name).HasMaxLength(160).IsRequired(); x.Property(v => v.Slug).HasMaxLength(100).IsRequired();
            x.Property(v => v.Description).HasMaxLength(2000); x.Property(v => v.DefaultCurrency).HasColumnType("char(3)"); x.Property(v => v.RowVersion).IsRowVersion();
            x.HasOne<Tenant>().WithOne(t => t.Business).HasForeignKey<Business>(v => v.TenantId).OnDelete(DeleteBehavior.NoAction);
            x.HasQueryFilter(v => v.TenantId == tenantContext.TenantId);
        });
        b.Entity<TenantUser>(x =>
        {
            x.ToTable("TenantUsers"); x.HasKey(v => new { v.TenantId, v.UserId }); x.HasIndex(v => new { v.UserId, v.Status });
            x.HasOne<Tenant>().WithMany().HasForeignKey(v => v.TenantId).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<Role>().WithMany().HasForeignKey(v => v.RoleId).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<Role>(x => { x.ToTable("DomainRoles"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(80).IsRequired(); x.Property(v => v.Name).HasMaxLength(120).IsRequired(); x.HasIndex(v => new { v.TenantId, v.Code }).IsUnique(); x.HasData(new Role { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), Code = "OWNER", Name = "Propietario", Scope = 1, IsSystem = true }); });
        b.Entity<Permission>(x => { x.ToTable("Permissions"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(120).IsRequired(); x.HasIndex(v => v.Code).IsUnique(); });
        b.Entity<RolePermission>(x => { x.ToTable("RolePermissions"); x.HasKey(v => new { v.RoleId, v.PermissionId }); x.HasOne<Role>().WithMany().HasForeignKey(v => v.RoleId).OnDelete(DeleteBehavior.NoAction); x.HasOne<Permission>().WithMany().HasForeignKey(v => v.PermissionId).OnDelete(DeleteBehavior.NoAction); });

        ConfigureTenantEntity<Catalog>(b, "Catalogs");
        b.Entity<Catalog>(x => { x.Property(v => v.Name).HasMaxLength(160).IsRequired(); x.Property(v => v.Slug).HasMaxLength(100).IsRequired(); x.Property(v => v.Description).HasMaxLength(1000); x.HasIndex(v => new { v.TenantId, v.Slug }).IsUnique(); });
        ConfigureTenantEntity<Category>(b, "Categories");
        b.Entity<Category>(x => { x.Property(v => v.Name).HasMaxLength(100).IsRequired(); x.HasAlternateKey(v => new { v.TenantId, v.Id }); x.HasIndex(v => new { v.TenantId, v.CatalogId, v.Name }).IsUnique(); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<Product>(b, "Products");
        b.Entity<Product>(x => { x.Property(v => v.Name).HasMaxLength(160).IsRequired(); x.Property(v => v.Description).HasMaxLength(2000); x.Property(v => v.Sku).HasMaxLength(80); x.Property(v => v.Price).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.HasAlternateKey(v => new { v.TenantId, v.Id }); x.HasIndex(v => new { v.TenantId, v.CatalogId, v.Status, v.SortOrder }); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.HasOne<Category>().WithMany().HasForeignKey(v => new { v.TenantId, v.CategoryId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.ToTable(t => t.HasCheckConstraint("CK_Products_Price_NonNegative", "[Price] >= 0")); });
        ConfigureTenantEntity<ProductImage>(b, "ProductImages");
        b.Entity<ProductImage>(x => { x.Property(v => v.StorageKey).HasMaxLength(500).IsRequired(); x.Property(v => v.ContentType).HasMaxLength(100).IsRequired(); x.Property(v => v.AltText).HasMaxLength(250); x.HasOne<Product>().WithMany().HasForeignKey(v => new { v.TenantId, v.ProductId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<QrConfiguration>(b, "QRConfigurations");
        b.Entity<QrConfiguration>(x => { x.Property(v => v.WatermarkText).HasMaxLength(100); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.HasIndex(v => new { v.TenantId, v.CatalogId }).IsUnique().HasFilter("[IsActive] = 1"); });

        b.Entity<SubscriptionPlan>(x => { x.ToTable("SubscriptionPlans"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(60).IsRequired(); x.Property(v => v.Name).HasMaxLength(120).IsRequired(); x.Property(v => v.Price).HasPrecision(19, 4); x.Property(v => v.ActivationPrice).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.HasIndex(v => new { v.Code, v.Version }).IsUnique(); x.HasData(
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000001"), Code = "FREE", Version = 1, Name = "Gratis", IsFree = true, Price = 0, ActivationPrice = 0, CatalogLimit = 1, CategoryLimit = 1, ProductLimit = 3, EffectiveFromUtc = new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc), IsPublished = true },
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000002"), Code = "PREMIUM", Version = 1, Name = "Premium", IsFree = false, Price = 100, ActivationPrice = 500, BillingPeriod = 1, CatalogLimit = -1, CategoryLimit = -1, ProductLimit = -1, EffectiveFromUtc = new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc), IsPublished = true }); });
        ConfigureTenantEntity<Subscription>(b, "Subscriptions");
        b.Entity<Subscription>(x => { x.Property(v => v.PlanCode).HasMaxLength(60); x.Property(v => v.PriceSnapshot).HasPrecision(19, 4); x.Property(v => v.ActivationPriceSnapshot).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(v => v.SubscriptionPlanId).OnDelete(DeleteBehavior.NoAction); x.HasIndex(v => new { v.TenantId, v.Status, v.CurrentPeriodEndUtc }); });
        ConfigureTenantEntity<SubscriptionHistory>(b, "SubscriptionHistory");
        b.Entity<SubscriptionHistory>(x => { x.Property(v => v.Reason).HasMaxLength(500); x.HasOne<Subscription>().WithMany().HasForeignKey(v => new { v.TenantId, v.SubscriptionId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<Payment>(b, "Payments");
        b.Entity<Payment>(x => { x.Property(v => v.Amount).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.Property(v => v.ValidationNote).HasMaxLength(500); x.HasOne<Subscription>().WithMany().HasForeignKey(v => new { v.TenantId, v.SubscriptionId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.HasIndex(v => new { v.TenantId, v.Status, v.SubmittedAtUtc }); x.ToTable(t => t.HasCheckConstraint("CK_Payments_Amount_Positive", "[Amount] > 0")); });
        ConfigureTenantEntity<PaymentReference>(b, "PaymentReferences");
        b.Entity<PaymentReference>(x => { x.Property(v => v.ReferenceValue).HasMaxLength(200).IsRequired(); x.HasOne<Payment>().WithMany().HasForeignKey(v => new { v.TenantId, v.PaymentId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<PaymentEvent>(b, "PaymentEvents");
        b.Entity<PaymentEvent>(x => { x.Property(v => v.Description).HasMaxLength(500); x.HasOne<Payment>().WithMany().HasForeignKey(v => new { v.TenantId, v.PaymentId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });

        ConfigureTenantEntity<BillingProfile>(b, "BillingProfiles");
        b.Entity<BillingProfile>(x => { x.Property(v => v.LegalName).HasMaxLength(200).IsRequired(); x.Property(v => v.TaxId).HasMaxLength(20).IsRequired(); x.Property(v => v.Email).HasMaxLength(254); });
        ConfigureTenantEntity<Invoice>(b, "Invoices");
        b.Entity<Invoice>(x => { x.Property(v => v.CfdiUuid).HasMaxLength(36); x.Property(v => v.Total).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.Property(v => v.ProviderCode).HasMaxLength(60); x.Property(v => v.ProviderDocumentId).HasMaxLength(200); x.HasIndex(v => v.CfdiUuid).IsUnique().HasFilter("[CfdiUuid] IS NOT NULL"); x.HasOne<BillingProfile>().WithMany().HasForeignKey(v => new { v.TenantId, v.BillingProfileId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<InvoiceEvent>(b, "InvoiceEvents");
        b.Entity<InvoiceEvent>(x => { x.Property(v => v.Message).HasMaxLength(1000); x.HasOne<Invoice>().WithMany().HasForeignKey(v => new { v.TenantId, v.InvoiceId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
    }

    private void ConfigureTenantEntity<TEntity>(ModelBuilder b, string table) where TEntity : class, ITenantOwned
    {
        var entity = b.Entity<TEntity>();
        entity.ToTable(table); entity.HasKey("Id"); entity.HasAlternateKey("TenantId", "Id");
        entity.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2(3)");
        entity.Property<byte[]>("RowVersion").IsRowVersion();
        entity.HasQueryFilter(e => e.TenantId == tenantContext.TenantId);
    }
}
