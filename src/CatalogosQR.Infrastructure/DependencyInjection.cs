using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using CatalogosQR.Application.Identity;
using CatalogosQR.Application.Catalogs;
using CatalogosQR.Infrastructure.Catalogs;
using CatalogosQR.Application.Payments;
using CatalogosQR.Infrastructure.Payments;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Infrastructure.Entitlements;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Infrastructure.Subscriptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogosQR.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogosInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:DefaultConnection.");
        services.AddDbContext<CatalogosQrDbContext>(options => options.UseSqlServer(connection));
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<IRegistrationService, RegistrationService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ICatalogMediaService, CatalogMediaService>();
        services.AddScoped<IQrCodeService, QrCodeService>();
        services.AddSingleton<IImageStorage, LocalImageStorage>();
        services.AddScoped<IManualPaymentService, ManualPaymentService>();
        services.AddScoped<IEntitlementService, PlanEntitlementService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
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
