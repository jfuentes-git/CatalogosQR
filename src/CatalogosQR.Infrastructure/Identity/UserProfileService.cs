using CatalogosQR.Application.Common;
using CatalogosQR.Application.Identity;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Identity;

public sealed class UserProfileService(
    CatalogosQrDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext) : IUserProfileService
{
    public async Task<UserProfileSummary> GetCurrentAsync(CancellationToken ct)
    {
        var userId = tenantContext.UserId ?? throw new UnauthorizedAccessException("Usuario no autenticado.");
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedAccessException("Usuario no encontrado.");

        string? businessName = null;
        if (tenantContext.TenantId.HasValue)
        {
            businessName = await db.Businesses.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TenantId == tenantContext.TenantId.Value)
                .Select(x => x.Name)
                .FirstOrDefaultAsync(ct);
        }

        var isDeactivated = false;
        string? deactivatedBusinessName = null;
        if (!tenantContext.TenantId.HasValue && !user.IsPlatformAdmin)
        {
            var now = DateTime.UtcNow;
            var hasPendingInvite = !string.IsNullOrWhiteSpace(user.NormalizedEmail) &&
                await db.TenantInvitations.IgnoreQueryFilters().AsNoTracking()
                    .AnyAsync(x => x.Email.ToUpper() == user.NormalizedEmail
                                   && x.AcceptedAtUtc == null
                                   && x.RevokedAtUtc == null
                                   && x.RejectedAtUtc == null
                                   && x.ExpiresAtUtc > now, ct);

            if (!hasPendingInvite)
            {
                var deactivatedMembership = await (from tu in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                                                   join b in db.Businesses.IgnoreQueryFilters().AsNoTracking() on tu.TenantId equals b.TenantId
                                                   where tu.UserId == userId && tu.Status == 0
                                                   orderby tu.JoinedAtUtc descending
                                                   select b.Name).FirstOrDefaultAsync(ct);
                if (deactivatedMembership is not null)
                {
                    isDeactivated = true;
                    deactivatedBusinessName = deactivatedMembership;
                }
            }
        }

        return new UserProfileSummary(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            user.PhoneNumber,
            user.JobTitle,
            tenantContext.TenantId,
            businessName,
            tenantContext.RoleId,
            tenantContext.RoleCode,
            tenantContext.RoleName,
            tenantContext.IsTenantOwner,
            user.IsPlatformAdmin,
            isDeactivated,
            deactivatedBusinessName,
            tenantContext.AllowedModuleCodes.OrderBy(x => x).ToArray());
    }

    public async Task<UserProfileSummary> UpdateCurrentAsync(UpdateUserProfileRequest request, CancellationToken ct)
    {
        var userId = tenantContext.UserId ?? throw new UnauthorizedAccessException("Usuario no autenticado.");
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedAccessException("Usuario no encontrado.");

        var displayName = request.DisplayName.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            throw new BusinessRuleException("El nombre completo es obligatorio.");

        user.DisplayName = displayName;
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.JobTitle = string.IsNullOrWhiteSpace(request.JobTitle) ? null : request.JobTitle.Trim();

        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
            throw new IdentityValidationException(result.Errors.Select(x => x.Description).ToArray());

        return await GetCurrentAsync(ct);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = tenantContext.UserId ?? throw new UnauthorizedAccessException("Usuario no autenticado.");
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedAccessException("Usuario no encontrado.");

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
            throw new IdentityValidationException(result.Errors.Select(x => x.Description).ToArray());
    }
}
