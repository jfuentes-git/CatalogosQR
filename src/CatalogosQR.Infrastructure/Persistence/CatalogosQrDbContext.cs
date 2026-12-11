using CatalogosQR.Domain.Catalog;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Tenancy;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Persistence;

public sealed class CatalogosQrDbContext: IdentityDbContext<ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole<Guid>, Guid>
{
    private TenantContext tenantContext;

    public CatalogosQrDbContext(DbContextOptions<CatalogosQrDbContext> options, TenantContext tenantContext) : base(options)
    {
        this.tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
    public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();
    public DbSet<Role> DomainRoles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Catalog> Catalogs => Set<Catalog>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<CatalogProduct> CatalogProducts => Set<CatalogProduct>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<QrConfiguration> QrConfigurations => Set<QrConfiguration>();
    public DbSet<CatalogDesign> CatalogDesigns => Set<CatalogDesign>();
    public DbSet<CatalogAsset> CatalogAssets => Set<CatalogAsset>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<PlanModule> PlanModules => Set<PlanModule>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<SubscriptionHistory> SubscriptionHistory => Set<SubscriptionHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentReference> PaymentReferences => Set<PaymentReference>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();
    public DbSet<BillingProfile> BillingProfiles => Set<BillingProfile>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceEvent> InvoiceEvents => Set<InvoiceEvent>();
    public DbSet<PlatformModule> PlatformModules => Set<PlatformModule>();
    public DbSet<TenantModuleSubscription> TenantModuleSubscriptions => Set<TenantModuleSubscription>();
    public DbSet<InventorySettings> InventorySettings => Set<InventorySettings>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<RawMaterial> RawMaterials => Set<RawMaterial>();
    public DbSet<RawMaterialMovement> RawMaterialMovements => Set<RawMaterialMovement>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<OrderCashPayment> OrderCashPayments => Set<OrderCashPayment>();
    public DbSet<CashRegisterCut> CashRegisterCuts => Set<CashRegisterCut>();
    public DbSet<CashRegisterMovement> CashRegisterMovements => Set<CashRegisterMovement>();
    public DbSet<CashRegister> CashRegisters => Set<CashRegister>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<BusinessOperatingHour> BusinessOperatingHours => Set<BusinessOperatingHour>();
    public DbSet<BusinessScheduleOverride> BusinessScheduleOverrides => Set<BusinessScheduleOverride>();
    public DbSet<BusinessNotification> BusinessNotifications => Set<BusinessNotification>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>(x =>
        {   x.ToTable("Users");
            x.Property(u => u.DisplayName).HasMaxLength(160);
            x.Property(u => u.JobTitle).HasMaxLength(80);
        });

        b.Entity<Microsoft.AspNetCore.Identity.IdentityRole<Guid>>().ToTable("IdentityRoles");

        b.Entity<Tenant>(x =>
        {
            x.ToTable("Tenants");
            x.HasKey(t => t.Id);
            x.HasAlternateKey(t => new { t.Id });
            x.Property(t => t.Key).HasMaxLength(80).IsRequired(); x.HasIndex(t => t.Key).IsUnique();
            x.Property(t => t.RowVersion).IsRowVersion();
        });

        b.Entity<Business>(x =>
        {
            x.ToTable("Businesses"); x.HasKey(v => v.Id); x.HasAlternateKey(v => new { v.TenantId, v.Id });
            x.HasIndex(v => v.TenantId).IsUnique(); x.HasIndex(v => v.Slug).IsUnique();
            x.Property(v => v.Name).HasMaxLength(160).IsRequired(); x.Property(v => v.Slug).HasMaxLength(100).IsRequired();
            x.Property(v => v.Description).HasMaxLength(2000); x.Property(v => v.WhatsAppNumber).HasMaxLength(20); x.Property(v => v.DefaultCurrency).HasColumnType("char(3)"); x.Property(v => v.RowVersion).IsRowVersion();
            x.Property(v => v.FacebookUrl).HasMaxLength(300); x.Property(v => v.InstagramUrl).HasMaxLength(300); x.Property(v => v.TwitterUrl).HasMaxLength(300);
            x.Property(v => v.StreetAddress).HasMaxLength(200); x.Property(v => v.Neighborhood).HasMaxLength(120); x.Property(v => v.City).HasMaxLength(100);
            x.Property(v => v.State).HasMaxLength(100); x.Property(v => v.PostalCode).HasMaxLength(20); x.Property(v => v.AddressReference).HasMaxLength(250);
            x.Property(v => v.Latitude).HasPrecision(9, 6);
            x.Property(v => v.Longitude).HasPrecision(9, 6);
            x.Property(v => v.IncludeDeliveryFeeInOrders).HasDefaultValue(false);
            x.Property(v => v.AutoCalculateDeliveryFee).HasDefaultValue(false);
            x.Property(v => v.DeliveryBaseFee).HasPrecision(19, 4);
            x.Property(v => v.DeliveryFeePerKm).HasPrecision(19, 4);
            x.Property(v => v.AllowDelivery).HasDefaultValue(true);
            x.Property(v => v.AllowPickup).HasDefaultValue(true);
            x.Property(v => v.AllowDineIn).HasDefaultValue(true);
            x.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Businesses_DeliveryBaseFee_NonNegative", "[DeliveryBaseFee] IS NULL OR [DeliveryBaseFee] >= 0");
                t.HasCheckConstraint("CK_Businesses_DeliveryFeePerKm_NonNegative", "[DeliveryFeePerKm] IS NULL OR [DeliveryFeePerKm] >= 0");
                t.HasCheckConstraint("CK_Businesses_AtLeastOneFulfillmentMethod", "[AllowDelivery] = 1 OR [AllowPickup] = 1 OR [AllowDineIn] = 1");
            });
            x.HasOne<Tenant>().WithOne(t => t.Business).HasForeignKey<Business>(v => v.TenantId).OnDelete(DeleteBehavior.NoAction);
            x.HasQueryFilter(v => v.TenantId == tenantContext.TenantId);
        });
        b.Entity<TenantUser>(x =>
        {
            x.ToTable("TenantUsers"); x.HasKey(v => new { v.TenantId, v.UserId }); x.HasIndex(v => new { v.UserId, v.Status });
            x.HasIndex(v => v.UserId).IsUnique().HasFilter("[Status] = 1");
            x.HasOne<Tenant>().WithMany().HasForeignKey(v => v.TenantId).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<Role>().WithMany().HasForeignKey(v => v.RoleId).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<Role>(x => { x.ToTable("DomainRoles"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(80).IsRequired(); x.Property(v => v.Name).HasMaxLength(120).IsRequired(); x.HasIndex(v => new { v.TenantId, v.Code }).IsUnique(); x.HasData(new Role { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), Code = "OWNER", Name = "Administrador", Scope = 1, IsSystem = true }, new Role { Id = Guid.Parse("20000000-0000-0000-0000-000000000002"), Code = "MEMBER", Name = "General", Scope = 1, IsSystem = true }); });
        b.Entity<Permission>(x => { x.ToTable("Permissions"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(120).IsRequired(); x.HasIndex(v => v.Code).IsUnique(); x.HasData(
            new Permission { Id = Guid.Parse("40000000-0000-0000-0000-000000000001"), Code = "module.catalogs", Description = "Acceso al módulo de Catálogos", ModuleCode = "CATALOGS", IsActive = true },
            new Permission { Id = Guid.Parse("40000000-0000-0000-0000-000000000002"), Code = "module.orders", Description = "Acceso al módulo de Pedidos", ModuleCode = "ORDERS", IsActive = true },
            new Permission { Id = Guid.Parse("40000000-0000-0000-0000-000000000003"), Code = "module.inventory", Description = "Acceso al módulo de Inventario", ModuleCode = "INVENTORY", IsActive = true },
            new Permission { Id = Guid.Parse("40000000-0000-0000-0000-000000000004"), Code = "module.cashier", Description = "Acceso al módulo de Caja", ModuleCode = "CASHIER", IsActive = true },
            new Permission { Id = Guid.Parse("40000000-0000-0000-0000-000000000005"), Code = "module.dashboard", Description = "Acceso al módulo de Dashboard BI", ModuleCode = "DASHBOARD", IsActive = true },
            new Permission { Id = Guid.Parse("40000000-0000-0000-0000-000000000006"), Code = "module.customers", Description = "Acceso al módulo de Clientes", ModuleCode = "CUSTOMERS", IsActive = true }); });
        b.Entity<RolePermission>(x => { x.ToTable("RolePermissions"); x.HasKey(v => new { v.RoleId, v.PermissionId }); x.HasOne<Role>().WithMany().HasForeignKey(v => v.RoleId).OnDelete(DeleteBehavior.NoAction); x.HasOne<Permission>().WithMany().HasForeignKey(v => v.PermissionId).OnDelete(DeleteBehavior.NoAction); x.HasData(
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000001") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000002") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000003") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000004") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000005") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000006") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000002"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000001") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000002"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000002") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000002"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000003") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000002"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000004") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000002"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000005") },
            new RolePermission { RoleId = Guid.Parse("20000000-0000-0000-0000-000000000002"), PermissionId = Guid.Parse("40000000-0000-0000-0000-000000000006") }); });
        ConfigureTenantEntity<TenantInvitation>(b, "TenantInvitations");
        b.Entity<TenantInvitation>(x => { x.Property(v => v.Email).HasMaxLength(254).IsRequired(); x.Property(v => v.TokenHash).HasMaxLength(64).IsRequired(); x.HasIndex(v => v.TokenHash).IsUnique(); x.HasIndex(v => new { v.TenantId, v.Email, v.AcceptedAtUtc, v.RevokedAtUtc, v.RejectedAtUtc }); x.HasOne<Tenant>().WithMany().HasForeignKey(v => v.TenantId).OnDelete(DeleteBehavior.NoAction); x.HasOne<Role>().WithMany().HasForeignKey(v => v.RoleId).OnDelete(DeleteBehavior.NoAction); });

        ConfigureTenantEntity<Catalog>(b, "Catalogs");
        b.Entity<Catalog>(x => { x.Property(v => v.Name).HasMaxLength(160).IsRequired(); x.Property(v => v.Slug).HasMaxLength(100).IsRequired(); x.Property(v => v.Description).HasMaxLength(1000); x.HasIndex(v => new { v.TenantId, v.Slug }).IsUnique(); });
        ConfigureTenantEntity<Category>(b, "Categories");
        b.Entity<Category>(x => { x.Property(v => v.Name).HasMaxLength(100).IsRequired(); x.HasAlternateKey(v => new { v.TenantId, v.Id }); x.HasIndex(v => new { v.TenantId, v.CatalogId, v.Name }).IsUnique(); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<Product>(b, "Products");
        b.Entity<Product>(x => { x.Property(v => v.Name).HasMaxLength(160).IsRequired(); x.Property(v => v.Description).HasMaxLength(2000); x.Property(v => v.Sku).HasMaxLength(80); x.Property(v => v.Price).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.HasAlternateKey(v => new { v.TenantId, v.Id }); x.HasIndex(v => new { v.TenantId, v.CatalogId, v.Status, v.SortOrder }); x.HasIndex(v => new { v.TenantId, v.Sku }).IsUnique().HasFilter("[Sku] IS NOT NULL"); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.HasOne<Category>().WithMany().HasForeignKey(v => new { v.TenantId, v.CategoryId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.ToTable(t => t.HasCheckConstraint("CK_Products_Price_NonNegative", "[Price] >= 0")); });
        ConfigureTenantEntity<CatalogProduct>(b, "CatalogProducts");
        b.Entity<CatalogProduct>(x =>
        {
            x.Property(v => v.PriceOverride).HasPrecision(19, 4);
            x.Property(v => v.RegularPrice).HasPrecision(19, 4);
            x.HasIndex(v => new { v.TenantId, v.CatalogId, v.ProductId }).IsUnique();
            x.HasIndex(v => new { v.TenantId, v.ProductId });
            x.HasIndex(v => new { v.TenantId, v.CatalogId, v.SortOrder });
            x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<Product>().WithMany().HasForeignKey(v => new { v.TenantId, v.ProductId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<Category>().WithMany().HasForeignKey(v => new { v.TenantId, v.CategoryId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.ToTable(t =>
            {
                t.HasCheckConstraint("CK_CatalogProducts_PriceOverrideNonNegative", "[PriceOverride] IS NULL OR [PriceOverride] >= 0");
                t.HasCheckConstraint("CK_CatalogProducts_RegularPriceNonNegative", "[RegularPrice] IS NULL OR [RegularPrice] >= 0");
            });
        });
        ConfigureTenantEntity<ProductImage>(b, "ProductImages");
        b.Entity<ProductImage>(x => { x.Property(v => v.StorageKey).HasMaxLength(500).IsRequired(); x.Property(v => v.ContentType).HasMaxLength(100).IsRequired(); x.Property(v => v.AltText).HasMaxLength(250); x.HasOne<Product>().WithMany().HasForeignKey(v => new { v.TenantId, v.ProductId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<QrConfiguration>(b, "QRConfigurations");
        b.Entity<QrConfiguration>(x => { x.Property(v => v.WatermarkText).HasMaxLength(100); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.HasIndex(v => new { v.TenantId, v.CatalogId }).IsUnique().HasFilter("[IsActive] = 1"); });
        ConfigureTenantEntity<CatalogDesign>(b, "CatalogDesigns");
        ConfigureTenantEntity<CatalogAsset>(b, "CatalogAssets");
        b.Entity<CatalogAsset>(x => { x.Property(v => v.AssetType).HasMaxLength(40).IsRequired(); x.Property(v => v.StorageKey).HasMaxLength(500).IsRequired(); x.Property(v => v.ContentType).HasMaxLength(100).IsRequired(); x.HasAlternateKey(v => new { v.TenantId, v.CatalogId, v.Id }); x.HasIndex(v => new { v.TenantId, v.CatalogId, v.AssetType, v.ArchivedAtUtc }); x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
        ConfigureTenantEntity<CatalogDesign>(b, "CatalogDesigns");
        b.Entity<CatalogDesign>(x => { x.Property(v => v.ThemeCode).HasMaxLength(40).IsRequired(); x.Property(v => v.FontCode).HasMaxLength(40).IsRequired(); x.Property(v => v.BackgroundCode).HasMaxLength(50).HasDefaultValue("none").IsRequired(); x.Property(v => v.PrimaryColor).HasColumnType("char(7)").IsRequired(); x.Property(v => v.AccentColor).HasColumnType("char(7)").IsRequired(); x.Property(v => v.BrandName).HasMaxLength(160); x.HasIndex(v => new { v.TenantId, v.CatalogId }).IsUnique(); x.HasOne<Catalog>().WithOne().HasForeignKey<CatalogDesign>(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey<Catalog>(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.HasOne<CatalogAsset>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId, v.LogoAssetId }).HasPrincipalKey(v => new { v.TenantId, v.CatalogId, v.Id }).OnDelete(DeleteBehavior.NoAction); x.ToTable(t => { t.HasCheckConstraint("CK_CatalogDesigns_PrimaryColor", "[PrimaryColor] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'"); t.HasCheckConstraint("CK_CatalogDesigns_AccentColor", "[AccentColor] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'"); }); });

        b.Entity<SubscriptionPlan>(x => { x.ToTable("SubscriptionPlans"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(60).IsRequired(); x.Property(v => v.Name).HasMaxLength(120).IsRequired(); x.Property(v => v.Price).HasPrecision(19, 4); x.Property(v => v.ActivationPrice).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.HasIndex(v => new { v.Code, v.Version }).IsUnique(); x.HasData(
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000001"), Code = "FREE", Version = 1, Name = "Gratis", IsFree = true, Price = 0, ActivationPrice = 0, CatalogLimit = 1, CategoryLimit = 1, ProductLimit = 5, RawMaterialLimit = 5, CashRegisterLimit = 0, CustomerLimit = 10, EffectiveFromUtc = new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc), IsPublished = true },
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000002"), Code = "PREMIUM", Version = 1, Name = "Premium", IsFree = false, Price = 100, ActivationPrice = 500, BillingPeriod = 1, CatalogLimit = -1, CategoryLimit = -1, ProductLimit = -1, RawMaterialLimit = -1, CashRegisterLimit = 10, CustomerLimit = -1, EffectiveFromUtc = new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc), IsPublished = false },
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000003"), Code = "STANDARD", Version = 1, Name = "Estándar", IsFree = false, Price = 10, Currency = "USD", BillingPeriod = 1, CatalogLimit = 1, CategoryLimit = 10, ProductLimit = 100, RawMaterialLimit = 100, UserLimit = 1, CashRegisterLimit = 0, CustomerLimit = 200, EffectiveFromUtc = new DateTime(2026, 11, 11, 0, 0, 0, DateTimeKind.Utc), IsPublished = true },
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000004"), Code = "PROFESSIONAL", Version = 1, Name = "Profesional", IsFree = false, Price = 15, Currency = "USD", BillingPeriod = 1, CatalogLimit = 3, CategoryLimit = 20, ProductLimit = 500, RawMaterialLimit = 500, UserLimit = 5, CashRegisterLimit = 2, CustomerLimit = 400, EffectiveFromUtc = new DateTime(2026, 11, 11, 0, 0, 0, DateTimeKind.Utc), IsPublished = true },
            new SubscriptionPlan { Id = Guid.Parse("10000000-0000-0000-0000-000000000005"), Code = "PREMIUM", Version = 2, Name = "Premium", IsFree = false, Price = 25, Currency = "USD", BillingPeriod = 1, CatalogLimit = -1, CategoryLimit = -1, ProductLimit = -1, RawMaterialLimit = -1, UserLimit = 10, CashRegisterLimit = 10, CustomerLimit = -1, EffectiveFromUtc = new DateTime(2026, 11, 11, 0, 0, 0, DateTimeKind.Utc), IsPublished = true }); });
        b.Entity<PlanModule>(x => { x.ToTable("PlanModules"); x.HasKey(v => new { v.SubscriptionPlanId, v.PlatformModuleId }); x.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(v => v.SubscriptionPlanId).OnDelete(DeleteBehavior.NoAction); x.HasOne<PlatformModule>().WithMany().HasForeignKey(v => v.PlatformModuleId).OnDelete(DeleteBehavior.NoAction); x.HasData(
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000001"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000005"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000002"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000001"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000002"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000002"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000002"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000003"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000002"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000004"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000002"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000005"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000003"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000002"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000003"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000005"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000004"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000001"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000004"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000002"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000004"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000003"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000004"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000004"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000004"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000005"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000005"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000001"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000005"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000002"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000005"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000003"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000005"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000004"), IsAvailable = true },
            new PlanModule { SubscriptionPlanId = Guid.Parse("10000000-0000-0000-0000-000000000005"), PlatformModuleId = Guid.Parse("30000000-0000-0000-0000-000000000005"), IsAvailable = true }); });
        b.Entity<ExchangeRate>(x => { x.ToTable("ExchangeRates"); x.HasKey(v => v.Id); x.Property(v => v.BaseCurrency).HasColumnType("char(3)"); x.Property(v => v.QuoteCurrency).HasColumnType("char(3)"); x.Property(v => v.Rate).HasPrecision(19, 8); x.Property(v => v.Provider).HasMaxLength(80).IsRequired(); x.HasIndex(v => new { v.BaseCurrency, v.QuoteCurrency, v.RateDate }).IsUnique(); x.ToTable(t => t.HasCheckConstraint("CK_ExchangeRates_Rate_Positive", "[Rate] > 0")); });
        ConfigureTenantEntity<Subscription>(b, "Subscriptions");
        b.Entity<Subscription>(x => { x.Property(v => v.PlanCode).HasMaxLength(60); x.Property(v => v.PriceSnapshot).HasPrecision(19, 4); x.Property(v => v.ActivationPriceSnapshot).HasPrecision(19, 4); x.Property(v => v.Currency).HasColumnType("char(3)"); x.Property(v => v.PendingPlanCode).HasMaxLength(60); x.Property(v => v.PendingPriceSnapshot).HasPrecision(19, 4); x.Property(v => v.PendingCurrency).HasColumnType("char(3)"); x.Property(v => v.PendingModules).HasMaxLength(200); x.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(v => v.SubscriptionPlanId).OnDelete(DeleteBehavior.NoAction); x.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(v => v.PendingPlanId).OnDelete(DeleteBehavior.NoAction); x.HasIndex(v => new { v.TenantId, v.Status, v.CurrentPeriodEndUtc }); });
        ConfigureTenantEntity<SubscriptionHistory>(b, "SubscriptionHistory");
        b.Entity<SubscriptionHistory>(x => 
        { x.Property(v => v.Reason).HasMaxLength(500);
         x.HasOne<Subscription>().WithMany().HasForeignKey(v => new { v.TenantId, v.SubscriptionId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction); });
       
         ConfigureTenantEntity<Payment>(b, "Payments");
         b.Entity<Payment>(x => 
        {
         x.Property(v => v.Amount).HasPrecision(19, 4);
         x.Property(v => v.Currency).HasColumnType("char(3)"); 
         x.Property(v => v.AmountUsdSnapshot).HasPrecision(19, 4);
         x.Property(v => v.ExchangeRateSnapshot).HasPrecision(19, 8); 
         x.Property(v => v.TargetPlanCode).HasMaxLength(60); 
         x.Property(v => v.SelectedModules).HasMaxLength(200);
         x.Property(v => v.ValidationNote).HasMaxLength(500); 
         x.Property(v => v.ExternalPaymentId).HasMaxLength(200);
         x.Property(v => v.ExternalPreferenceId).HasMaxLength(200);
         x.Property(v => v.ExternalReference).HasMaxLength(200);
         x.Property(v => v.FailureReason).HasMaxLength(500);
         x.HasOne<Subscription>().WithMany().HasForeignKey(v => new { v.TenantId, v.SubscriptionId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
         x.HasIndex(v => new { v.TenantId, v.Status, v.SubmittedAtUtc });
         x.HasIndex(v => new { v.Provider, v.ExternalPaymentId }).IsUnique().HasFilter("[ExternalPaymentId] IS NOT NULL");
         x.ToTable(t => t.HasCheckConstraint("CK_Payments_Amount_Positive", "[Amount] > 0")); });
        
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

        b.Entity<PlatformModule>(x =>
        {
            x.ToTable("PlatformModules"); x.HasKey(v => v.Id); x.Property(v => v.Code).HasMaxLength(80).IsRequired();
            x.Property(v => v.Name).HasMaxLength(120).IsRequired(); x.HasIndex(v => v.Code).IsUnique();
            x.HasData(
                new PlatformModule { Id = Guid.Parse("30000000-0000-0000-0000-000000000001"), Code = "INVENTORY", Name = "Inventario", IsActive = true },
                new PlatformModule { Id = Guid.Parse("30000000-0000-0000-0000-000000000002"), Code = "ORDERS", Name = "Pedidos", IsActive = true },
                new PlatformModule { Id = Guid.Parse("30000000-0000-0000-0000-000000000003"), Code = "CASHIER", Name = "Caja", IsActive = true },
                new PlatformModule { Id = Guid.Parse("30000000-0000-0000-0000-000000000004"), Code = "DASHBOARD", Name = "Dashboard BI", IsActive = true },
                new PlatformModule { Id = Guid.Parse("30000000-0000-0000-0000-000000000005"), Code = "CUSTOMERS", Name = "Clientes", IsActive = true });
        });
        ConfigureTenantEntity<TenantModuleSubscription>(b, "TenantModuleSubscriptions");
        b.Entity<TenantModuleSubscription>(x =>
        {
            x.Property(v => v.Reason).HasMaxLength(300);
            x.HasOne<PlatformModule>().WithMany().HasForeignKey(v => v.PlatformModuleId).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.PlatformModuleId, v.Status });
        });
        ConfigureTenantEntity<InventorySettings>(b, "InventorySettings");
        b.Entity<InventorySettings>(x => x.HasIndex(v => v.TenantId).IsUnique());
        ConfigureTenantEntity<InventoryItem>(b, "InventoryItems");
        b.Entity<InventoryItem>(x =>
        {
            x.Property(v => v.QuantityOnHand).HasPrecision(19, 4); x.Property(v => v.QuantityReserved).HasPrecision(19, 4).HasDefaultValue(0m); x.Property(v => v.UnitCode).HasMaxLength(20).IsRequired(); x.Property(v => v.ReorderLevel).HasPrecision(19, 4);
            x.HasIndex(v => new { v.TenantId, v.ProductId }).IsUnique();
            x.HasOne<Product>().WithMany().HasForeignKey(v => new { v.TenantId, v.ProductId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.ToTable(t => { t.HasCheckConstraint("CK_InventoryItems_QuantityNonNegative", "[QuantityOnHand] >= 0"); t.HasCheckConstraint("CK_InventoryItems_QuantityReservedNonNegative", "[QuantityReserved] >= 0"); t.HasCheckConstraint("CK_InventoryItems_ReorderLevelNonNegative", "[ReorderLevel] IS NULL OR [ReorderLevel] >= 0"); });
        });
        ConfigureTenantEntity<InventoryMovement>(b, "InventoryMovements");
        b.Entity<InventoryMovement>(x =>
        {
            x.Property(v => v.QuantityChange).HasPrecision(19, 4); x.Property(v => v.IdempotencyKey).HasMaxLength(100); x.Property(v => v.Note).HasMaxLength(500);
            x.HasOne<InventoryItem>().WithMany().HasForeignKey(v => new { v.TenantId, v.InventoryItemId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<Order>().WithMany().HasForeignKey(v => new { v.TenantId, v.OrderId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.InventoryItemId, v.OccurredAtUtc });
            x.HasIndex(v => new { v.TenantId, v.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
            x.ToTable(t => t.HasCheckConstraint("CK_InventoryMovements_QuantityNonZero", "[QuantityChange] <> 0"));
        });
        ConfigureTenantEntity<RawMaterial>(b, "RawMaterials");
        b.Entity<RawMaterial>(x =>
        {
            x.Property(v => v.Name).HasMaxLength(160).IsRequired();
            x.Property(v => v.Sku).HasMaxLength(80);
            x.Property(v => v.Category).HasMaxLength(100);
            x.Property(v => v.UnitCode).HasMaxLength(20).IsRequired();
            x.Property(v => v.QuantityOnHand).HasPrecision(19, 4);
            x.Property(v => v.ReorderLevel).HasPrecision(19, 4);
            x.Property(v => v.UnitCost).HasPrecision(19, 4);
            x.Property(v => v.Currency).HasColumnType("char(3)");
            x.Property(v => v.SupplierName).HasMaxLength(160);
            x.Property(v => v.Notes).HasMaxLength(500);
            x.HasAlternateKey(v => new { v.TenantId, v.Id });
            x.HasIndex(v => new { v.TenantId, v.Name });
            x.HasIndex(v => new { v.TenantId, v.Sku }).IsUnique().HasFilter("[Sku] IS NOT NULL");
            x.ToTable(t =>
            {
                t.HasCheckConstraint("CK_RawMaterials_QuantityNonNegative", "[QuantityOnHand] >= 0");
                t.HasCheckConstraint("CK_RawMaterials_ReorderLevelNonNegative", "[ReorderLevel] IS NULL OR [ReorderLevel] >= 0");
                t.HasCheckConstraint("CK_RawMaterials_UnitCostNonNegative", "[UnitCost] IS NULL OR [UnitCost] >= 0");
            });
        });
        ConfigureTenantEntity<RawMaterialMovement>(b, "RawMaterialMovements");
        b.Entity<RawMaterialMovement>(x =>
        {
            x.Property(v => v.QuantityChange).HasPrecision(19, 4);
            x.Property(v => v.UnitCostSnapshot).HasPrecision(19, 4);
            x.Property(v => v.Note).HasMaxLength(500);
            x.HasOne<RawMaterial>().WithMany().HasForeignKey(v => new { v.TenantId, v.RawMaterialId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.RawMaterialId, v.OccurredAtUtc });
            x.ToTable(t => t.HasCheckConstraint("CK_RawMaterialMovements_QuantityNonZero", "[QuantityChange] <> 0"));
        });
        ConfigureTenantEntity<Order>(b, "Orders");
        b.Entity<Order>(x =>
        {
            x.Property(v => v.OrderNumber).HasMaxLength(40).IsRequired(); x.Property(v => v.CustomerName).HasMaxLength(160).IsRequired(); x.Property(v => v.CustomerPhone).HasMaxLength(40).IsRequired();
            x.Property(v => v.DeliveryAddress).HasMaxLength(500); x.Property(v => v.TableNumber).HasMaxLength(40); x.Property(v => v.Notes).HasMaxLength(1000); x.Property(v => v.Currency).HasColumnType("char(3)"); x.Property(v => v.DeliveryFee).HasPrecision(19, 4).HasDefaultValue(0m); x.Property(v => v.DeliveryDistanceKm).HasPrecision(9, 2); x.Property(v => v.Subtotal).HasPrecision(19, 4); x.Property(v => v.IdempotencyKey).HasMaxLength(100).IsRequired(); x.Property(v => v.StatusNote).HasMaxLength(500);
            x.HasAlternateKey(v => new { v.TenantId, v.Id }); x.HasIndex(v => new { v.TenantId, v.OrderNumber }).IsUnique(); x.HasIndex(v => new { v.TenantId, v.Status, v.PlacedAtUtc }); x.HasIndex(v => new { v.TenantId, v.IdempotencyKey }).IsUnique();
            x.HasIndex(v => new { v.TenantId, v.PaymentStatus, v.PlacedAtUtc });
            x.HasIndex(v => new { v.TenantId, v.CustomerId, v.PlacedAtUtc });
            x.HasOne<Catalog>().WithMany().HasForeignKey(v => new { v.TenantId, v.CatalogId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.ToTable(t => { t.HasCheckConstraint("CK_Orders_SubtotalNonNegative", "[Subtotal] >= 0"); t.HasCheckConstraint("CK_Orders_DeliveryFeeNonNegative", "[DeliveryFee] >= 0"); t.HasCheckConstraint("CK_Orders_DeliveryDistanceKm_NonNegative", "[DeliveryDistanceKm] IS NULL OR [DeliveryDistanceKm] >= 0"); });
        });
        ConfigureTenantEntity<OrderCashPayment>(b, "OrderCashPayments");
        b.Entity<OrderCashPayment>(x =>
        {
            x.Property(v => v.AmountDue).HasPrecision(19, 4);
            x.Property(v => v.AmountReceived).HasPrecision(19, 4);
            x.Property(v => v.ChangeGiven).HasPrecision(19, 4);
            x.Property(v => v.Currency).HasColumnType("char(3)");
            x.Property(v => v.Reference).HasMaxLength(100);
            x.Property(v => v.Note).HasMaxLength(500);
            x.HasOne<Order>().WithMany().HasForeignKey(v => new { v.TenantId, v.OrderId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.OrderId }).IsUnique();
            x.HasIndex(v => new { v.TenantId, v.PaidAtUtc });
            x.HasIndex(v => new { v.TenantId, v.CashRegisterCutId });
        });
        ConfigureTenantEntity<CashRegisterCut>(b, "CashRegisterCuts");
        b.Entity<CashRegisterCut>(x =>
        {
            x.Property(v => v.RegisterCode).HasMaxLength(40).HasDefaultValue("CAJA-1").IsRequired();
            x.Property(v => v.CutNumber).HasMaxLength(40).IsRequired();
            x.Property(v => v.OpenedByName).HasMaxLength(160);
            x.Property(v => v.ActiveCashierName).HasMaxLength(160);
            x.Property(v => v.HandoverFromName).HasMaxLength(160);
            x.Property(v => v.HandoverNote).HasMaxLength(500);
            x.Property(v => v.HandoverExpectedCash).HasPrecision(19, 4);
            x.Property(v => v.HandoverCountedCash).HasPrecision(19, 4);
            x.Property(v => v.HandoverCashDifference).HasPrecision(19, 4);
            x.Property(v => v.TotalPaidAmount).HasPrecision(19, 4);
            x.Property(v => v.SubtotalWithoutTax).HasPrecision(19, 4);
            x.Property(v => v.Tax16Included).HasPrecision(19, 4);
            x.Property(v => v.CashTotal).HasPrecision(19, 4);
            x.Property(v => v.CardTotal).HasPrecision(19, 4);
            x.Property(v => v.TransferTotal).HasPrecision(19, 4);
            x.Property(v => v.OtherTotal).HasPrecision(19, 4);
            x.Property(v => v.InitialFloat).HasPrecision(19, 4);
            x.Property(v => v.CashInTotal).HasPrecision(19, 4);
            x.Property(v => v.CashOutTotal).HasPrecision(19, 4);
            x.Property(v => v.ExpectedCash).HasPrecision(19, 4);
            x.Property(v => v.CountedCash).HasPrecision(19, 4);
            x.Property(v => v.CashDifference).HasPrecision(19, 4);
            x.Property(v => v.Currency).HasColumnType("char(3)");
            x.Property(v => v.ClosedByName).HasMaxLength(160);
            x.Property(v => v.Note).HasMaxLength(500);
            x.HasIndex(v => new { v.TenantId, v.CutNumber }).IsUnique();
            x.HasIndex(v => new { v.TenantId, v.RegisterCode }).IsUnique().HasFilter("[Status] = 0");
            x.HasIndex(v => new { v.TenantId, v.CutDateLocal, v.OpenedAtUtc });
        });
        ConfigureTenantEntity<CashRegisterMovement>(b, "CashRegisterMovements");
        b.Entity<CashRegisterMovement>(x =>
        {
            x.Property(v => v.RegisterCode).HasMaxLength(40).HasDefaultValue("CAJA-1").IsRequired();
            x.Property(v => v.Amount).HasPrecision(19, 4);
            x.Property(v => v.Reason).HasMaxLength(80).IsRequired();
            x.Property(v => v.Note).HasMaxLength(500);
            x.Property(v => v.Currency).HasColumnType("char(3)");
            x.Property(v => v.ActorName).HasMaxLength(160);
            x.HasIndex(v => new { v.TenantId, v.CashRegisterCutId, v.OccurredAtUtc });
            x.ToTable(t => t.HasCheckConstraint("CK_CashRegisterMovements_Amount_Positive", "[Amount] > 0"));
        });
        ConfigureTenantEntity<CashRegister>(b, "CashRegisters");
        b.Entity<CashRegister>(x =>
        {
            x.Property(v => v.Code).HasMaxLength(40).IsRequired();
            x.Property(v => v.Name).HasMaxLength(100).IsRequired();
            x.HasIndex(v => new { v.TenantId, v.Code }).IsUnique();
            x.HasIndex(v => new { v.TenantId, v.Name }).IsUnique();
        });
        ConfigureTenantEntity<Customer>(b, "Customers");
        b.Entity<Customer>(x =>
        {
            x.Property(v => v.Name).HasMaxLength(160).IsRequired();
            x.Property(v => v.Phone).HasMaxLength(40);
            x.Property(v => v.NormalizedPhone).HasMaxLength(40);
            x.Property(v => v.Email).HasMaxLength(254);
            x.Property(v => v.DeliveryAddress).HasMaxLength(500);
            x.HasIndex(v => new { v.TenantId, v.NormalizedPhone }).IsUnique().HasFilter("[NormalizedPhone] IS NOT NULL");
            x.HasIndex(v => new { v.TenantId, v.IsGeneralPublic }).IsUnique().HasFilter("[IsGeneralPublic] = 1");
            x.HasIndex(v => new { v.TenantId, v.IsActive, v.CreatedAtUtc });
        });
        ConfigureTenantEntity<BusinessOperatingHour>(b, "BusinessOperatingHours");
        b.Entity<BusinessOperatingHour>(x =>
        {
            x.HasIndex(v => new { v.TenantId, v.DayOfWeek }).IsUnique();
        });
        ConfigureTenantEntity<BusinessScheduleOverride>(b, "BusinessScheduleOverrides");
        b.Entity<BusinessScheduleOverride>(x =>
        {
            x.Property(v => v.Note).HasMaxLength(200);
            x.HasIndex(v => new { v.TenantId, v.Date }).IsUnique();
        });
        ConfigureTenantEntity<OrderItem>(b, "OrderItems");
        b.Entity<OrderItem>(x =>
        {
            x.Property(v => v.ProductNameSnapshot).HasMaxLength(160).IsRequired(); x.Property(v => v.SkuSnapshot).HasMaxLength(80); x.Property(v => v.UnitPrice).HasPrecision(19, 4); x.Property(v => v.Quantity).HasPrecision(19, 4); x.Property(v => v.LineTotal).HasPrecision(19, 4);
            x.HasOne<Order>().WithMany().HasForeignKey(v => new { v.TenantId, v.OrderId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<Product>().WithMany().HasForeignKey(v => new { v.TenantId, v.ProductId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.OrderId });
            x.ToTable(t => { t.HasCheckConstraint("CK_OrderItems_UnitPriceNonNegative", "[UnitPrice] >= 0"); t.HasCheckConstraint("CK_OrderItems_QuantityPositive", "[Quantity] > 0"); t.HasCheckConstraint("CK_OrderItems_LineTotalNonNegative", "[LineTotal] >= 0"); });
        });
        ConfigureTenantEntity<OrderStatusHistory>(b, "OrderStatusHistory");
        b.Entity<OrderStatusHistory>(x =>
        {
            x.Property(v => v.Note).HasMaxLength(500); x.HasOne<Order>().WithMany().HasForeignKey(v => new { v.TenantId, v.OrderId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.OrderId, v.OccurredAtUtc });
        });
        ConfigureTenantEntity<BusinessNotification>(b, "BusinessNotifications");
        b.Entity<BusinessNotification>(x =>
        {
            x.Property(v => v.Type).HasMaxLength(60).IsRequired(); x.Property(v => v.Message).HasMaxLength(500).IsRequired();
            x.HasOne<Order>().WithMany().HasForeignKey(v => new { v.TenantId, v.OrderId }).HasPrincipalKey(v => new { v.TenantId, v.Id }).OnDelete(DeleteBehavior.NoAction);
            x.HasOne<TenantUser>().WithMany().HasForeignKey(v => new { v.TenantId, v.UserId }).HasPrincipalKey(v => new { v.TenantId, v.UserId }).OnDelete(DeleteBehavior.NoAction);
            x.HasIndex(v => new { v.TenantId, v.UserId, v.ReadAtUtc, v.CreatedAtUtc });
            x.HasIndex(v => new { v.TenantId, v.UserId, v.OrderId }).IsUnique();
        });
    }

    private void ConfigureTenantEntity<TEntity>(ModelBuilder b, string table) where TEntity : class, ITenantOwned
    {
        var entity = b.Entity<TEntity>();
        entity.ToTable(table); entity.HasKey("Id"); entity.HasAlternateKey("TenantId", "Id");
        entity.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2(3)");
        entity.Property<byte[]>("RowVersion").IsRowVersion();
        entity.HasQueryFilter(e => e.TenantId == tenantContext.TenantId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenantWriteIsolation();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceTenantWriteIsolation();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceTenantWriteIsolation()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (entry.Entity.TenantId == Guid.Empty)
                throw new InvalidOperationException($"No se puede guardar la entidad '{entry.Entity.GetType().Name}' sin un TenantId válido.");

            if (tenantContext.TenantId.HasValue && !tenantContext.BypassRls && entry.Entity.TenantId != tenantContext.TenantId.Value)
                throw new UnauthorizedAccessException("Violación de aislamiento multi-tenant: no está permitido modificar datos de otro negocio.");
        }
    }
}
