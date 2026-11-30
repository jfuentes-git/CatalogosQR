using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Email;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using CatalogosQR.Application.Identity;
using CatalogosQR.Application.Catalogs;
using CatalogosQR.Infrastructure.Catalogs;
using CatalogosQR.Application.Payments;
using CatalogosQR.Infrastructure.Payments;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Infrastructure.Subscriptions;
using CatalogosQR.Application.Inventory;
using CatalogosQR.Infrastructure.Inventory;
using CatalogosQR.Application.Orders;
using CatalogosQR.Infrastructure.Orders;
using CatalogosQR.Application.Cashier;
using CatalogosQR.Infrastructure.Cashier;
using CatalogosQR.Application.Business;
using CatalogosQR.Infrastructure.Schedules;
using CatalogosQR.Application.Customers;
using CatalogosQR.Infrastructure.Customers;
using CatalogosQR.Application.Dashboard;
using CatalogosQR.Infrastructure.Dashboard;
using CatalogosQR.Application.Support;
using CatalogosQR.Infrastructure.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using CatalogosQR.Infrastructure.Entitlements;

namespace CatalogosQR.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogosInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:DefaultConnection.");
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantSessionContextInterceptor>();
        services.AddDbContext<CatalogosQrDbContext>((sp, options) =>
            options.UseSqlServer(connection)
                .AddInterceptors(sp.GetRequiredService<TenantSessionContextInterceptor>()));
        services.AddScoped<IRegistrationService, RegistrationService>();
        services.Configure<SmtpEmailOptions>(configuration.GetSection(SmtpEmailOptions.SectionName));
        services.AddScoped<IEmailSenderService, SmtpEmailSenderService>();
        services.AddScoped<IPasswordRecoveryService, PasswordRecoveryService>();
        services.AddScoped<ITenantInvitationService, TenantInvitationService>();
        services.AddScoped<IUserProfileService, UserProfileService>();
        services.AddScoped<ITeamManagementService, TeamManagementService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ICatalogMediaService, CatalogMediaService>();
        services.AddScoped<ICatalogDesignService, CatalogDesignService>();
        services.AddScoped<IQrCodeService, QrCodeService>();
        services.AddSingleton<IImageStorage, LocalImageStorage>();
        services.AddScoped<IManualPaymentService, ManualPaymentService>();
        services.AddScoped<IMercadoPagoPaymentService, MercadoPagoPaymentService>();
        services.AddHttpClient("MercadoPago", client => client.BaseAddress = new Uri("https://api.mercadopago.com"));
        services.AddScoped<IEntitlementService, PlanEntitlementService>();
        services.Configure<SubscriptionEntitlementOptions>(configuration.GetSection("Subscriptions"));
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IPublicPlanQueryService, PublicPlanQueryService>();
        services.AddHttpClient<IExchangeRateService, ExchangeRateService>(client => client.BaseAddress = new Uri("https://api.frankfurter.dev"));
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ICashierService, CashierService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IBusinessScheduleService, BusinessScheduleService>();
        services.AddScoped<IDashboardAnalyticsService, DashboardAnalyticsService>();
        services.Configure<SupportAiOptions>(configuration.GetSection(SupportAiOptions.SectionName));
        services.AddHttpClient<IChatClient, ResilientSupportChatClient>();
        services.AddScoped<ISupportAssistantService, RagSupportAssistantService>();
        services.AddScoped<IPlatformModuleService, PlatformModuleService>();
        services.AddHostedService<SubscriptionExpiryHostedService>();

        services.AddIdentityApiEndpoints<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 10;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

        }).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<CatalogosQrDbContext>()
          .AddClaimsPrincipalFactory<PlatformClaimsPrincipalFactory>();

        return services;
    }
}
