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
            tenantContext.UserId = userId;
            var memberships = db.TenantUsers.Where(x => x.UserId == userId && x.Status == 1);
            var tenantKey = context.Request.Headers["X-Tenant-Key"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenantKey))
                memberships = memberships.Where(x => db.Tenants.Any(t => t.Id == x.TenantId && t.Key == tenantKey && t.Status == Domain.Shared.TenantStatus.Active));
            var membership = await memberships.Join(db.DomainRoles, x => x.RoleId, x => x.Id, (membership, role) => new { membership.TenantId, role.Code })
                .Select(x => new { TenantId = (Guid?)x.TenantId, x.Code }).FirstOrDefaultAsync(context.RequestAborted);
            tenantContext.TenantId = membership?.TenantId;
            tenantContext.CanManageCatalogDesign = tenantContext.IsPlatformAdmin || membership?.Code == "OWNER";
        }
        await next(context);
    }
}
