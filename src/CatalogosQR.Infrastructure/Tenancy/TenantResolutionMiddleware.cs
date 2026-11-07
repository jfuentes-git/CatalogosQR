using System.Security.Claims;
using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

namespace CatalogosQR.Infrastructure.Tenancy;

public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, CatalogosQrDbContext db)
    {
        tenantContext.IsPlatformAdmin = context.User.HasClaim("platform_admin", "true");
        var userValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(userValue, out var userId))
        {
            var memberships = db.TenantUsers.Where(x => x.UserId == userId && x.Status == 1);
            var tenantKey = context.Request.Headers["X-Tenant-Key"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenantKey))
                memberships = memberships.Where(x => db.Tenants.Any(t => t.Id == x.TenantId && t.Key == tenantKey && t.Status == Domain.Shared.TenantStatus.Active));
            var tenantId = await memberships.Select(x => (Guid?)x.TenantId).FirstOrDefaultAsync(context.RequestAborted);
            tenantContext.TenantId = tenantId;
        }
        await next(context);
    }
}
