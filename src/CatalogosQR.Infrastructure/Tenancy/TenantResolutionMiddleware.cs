using System.Security.Claims;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

namespace CatalogosQR.Infrastructure.Tenancy;

public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    private static readonly string[] AllOperationalModules = ["CATALOGS", "ORDERS", "INVENTORY", "CASHIER", "DASHBOARD", "CUSTOMERS"];

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, CatalogosQrDbContext db)
    {
        tenantContext.IsPlatformAdmin = context.User.HasClaim("platform_admin", "true");
        var path = context.Request.Path.Value ?? string.Empty;
        var isAuthenticated = context.User.Identity?.IsAuthenticated == true;

        // Habilita bypass de RLS únicamente en flujos sin tenant previo (públicos, imágenes públicas,
        // auth, webhooks, invitaciones pendientes) o en rutas de consola administrativa de PlatformAdmin.
        var isPublicOrCrossTenantLookupRoute =
            path.StartsWith("/api/public/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/catalogs/images/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/catalogs/design-assets/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/tenant/invitations/pending", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/tenant/invitations/accept", StringComparison.OrdinalIgnoreCase);

        var isAdminPlatformRoute = tenantContext.IsPlatformAdmin && (
            path.StartsWith("/api/admin/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/payments/admin/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/subscriptions/admin/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/help/", StringComparison.OrdinalIgnoreCase));

        tenantContext.BypassRls = !isAuthenticated || isPublicOrCrossTenantLookupRoute || isAdminPlatformRoute;

        var userValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(userValue, out var userId))
        {
            tenantContext.UserId = userId;
            var memberships = db.TenantUsers.AsNoTracking().Where(x => x.UserId == userId && x.Status == 1);
            var tenantKey = context.Request.Headers["X-Tenant-Key"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenantKey))
                memberships = memberships.Where(x => db.Tenants.Any(t => t.Id == x.TenantId && t.Key == tenantKey && t.Status == Domain.Shared.TenantStatus.Active));

            var membership = await memberships
                .Join(db.DomainRoles.AsNoTracking(), x => x.RoleId, x => x.Id, (m, r) => new { m.TenantId, m.RoleId, r.Code, r.Name })
                .Select(x => new { TenantId = (Guid?)x.TenantId, x.RoleId, x.Code, x.Name })
                .FirstOrDefaultAsync(context.RequestAborted);

            tenantContext.TenantId = membership?.TenantId;
            if (membership is null && isAuthenticated)
            {
                // Usuario autenticado sin negocio activo aún (ej. revisando invitaciones pendientes o perfil).
                tenantContext.BypassRls = true;
            }
            tenantContext.RoleId = membership?.RoleId;
            tenantContext.RoleCode = membership?.Code;
            tenantContext.RoleName = membership?.Name;
            tenantContext.IsTenantOwner = membership?.Code == "OWNER";
            tenantContext.CanManageCatalogDesign = tenantContext.IsPlatformAdmin || tenantContext.IsTenantOwner;

            if (membership is not null)
            {
                if (tenantContext.IsPlatformAdmin || membership.Code is "OWNER" or "MEMBER")
                {
                    tenantContext.AllowedModuleCodes = new HashSet<string>(AllOperationalModules, StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    var moduleCodes = await (from rp in db.RolePermissions.AsNoTracking()
                                             join p in db.Permissions.AsNoTracking() on rp.PermissionId equals p.Id
                                             where rp.RoleId == membership.RoleId && p.IsActive
                                             select p.ModuleCode).ToListAsync(context.RequestAborted);
                    tenantContext.AllowedModuleCodes = new HashSet<string>(moduleCodes, StringComparer.OrdinalIgnoreCase);
                }
            }
        }
        await next(context);
    }
}
