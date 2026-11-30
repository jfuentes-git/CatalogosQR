using System.Data;
using System.Globalization;
using System.Text;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Identity;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Domain.Tenancy;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Identity;

public sealed class TeamManagementService(
    CatalogosQrDbContext db,
    ITenantContext tenantContext,
    IEntitlementService entitlements) : ITeamManagementService
{
    private static readonly Guid OwnerRoleId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid MemberRoleId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly string[] ValidModuleCodes = ["CATALOGS", "ORDERS", "INVENTORY", "CASHIER", "DASHBOARD", "CUSTOMERS"];

    private static readonly (string Name, string[] Modules)[] SuggestedRoles =
    [
        ("Ventas", ["CATALOGS", "ORDERS", "CUSTOMERS"]),
        ("Cajero", ["ORDERS", "CASHIER"]),
        ("Cocinero", ["ORDERS"]),
        ("Mesero", ["CATALOGS", "ORDERS"]),
        ("Control", ["CATALOGS", "ORDERS", "INVENTORY", "CASHIER", "CUSTOMERS"]),
        ("Almacén", ["INVENTORY"])
    ];

    public async Task<TeamOverviewResponse> GetOverviewAsync(CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var now = DateTime.UtcNow;

        var (plan, userLimit) = await GetEffectivePlanAsync(tenantId, ct);

        var members = await (from tu in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                             join u in db.Users.AsNoTracking() on tu.UserId equals u.Id
                             join r in db.DomainRoles.AsNoTracking() on tu.RoleId equals r.Id
                             where tu.TenantId == tenantId
                             orderby r.Code == "OWNER" ? 0 : 1, tu.Status descending, u.DisplayName
                             select new TeamMemberSummary(
                                 u.Id,
                                 u.DisplayName,
                                 u.Email ?? string.Empty,
                                 u.PhoneNumber,
                                 u.JobTitle,
                                 r.Id,
                                 r.Code,
                                 r.Name,
                                 r.Code == "OWNER",
                                 tu.Status == 1,
                                 tu.JoinedAtUtc)).ToListAsync(ct);

        var pendingInvitations = await (from inv in db.TenantInvitations.IgnoreQueryFilters().AsNoTracking()
                                        join r in db.DomainRoles.AsNoTracking() on inv.RoleId equals r.Id
                                        where inv.TenantId == tenantId
                                              && inv.AcceptedAtUtc == null
                                              && inv.RevokedAtUtc == null
                                              && inv.RejectedAtUtc == null
                                              && inv.ExpiresAtUtc > now
                                        orderby inv.CreatedAtUtc descending
                                        select new TeamPendingInvitationSummary(
                                            inv.Id,
                                            inv.Email,
                                            r.Id,
                                            r.Name,
                                            inv.CreatedAtUtc,
                                            inv.ExpiresAtUtc)).ToListAsync(ct);

        var activeUsers = members.Count(x => x.IsActive);
        var pendingCount = pendingInvitations.Count;
        var occupied = activeUsers + pendingCount;
        int? available = userLimit < 0 ? null : Math.Max(0, userLimit - occupied);

        return new TeamOverviewResponse(
            new TeamSeatsSummary(plan.Name, userLimit, activeUsers, pendingCount, occupied, available),
            members,
            pendingInvitations);
    }

    public async Task<TeamMemberSummary> SetMemberActiveAsync(Guid memberUserId, bool isActive, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var membership = await db.TenantUsers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == memberUserId, ct)
            ?? throw new KeyNotFoundException("El usuario no pertenece a este negocio.");

        var role = await db.DomainRoles.AsNoTracking().SingleAsync(x => x.Id == membership.RoleId, ct);

        if (!isActive)
        {
            if (role.Code == "OWNER")
                throw new BusinessRuleException("No puedes desactivar al administrador actual. Primero transfiere la administración a otro miembro activo.");

            membership.Status = 0;
            await db.SaveChangesAsync(ct);
        }
        else if (membership.Status != 1)
        {
            var activeInOtherTenant = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(x => x.UserId == memberUserId && x.TenantId != tenantId && x.Status == 1, ct);
            if (activeInOtherTenant)
                throw new BusinessRuleException("Esta cuenta ya se encuentra activa en otro negocio y no puede reactivarse aquí.");

            var (plan, userLimit) = await GetEffectivePlanAsync(tenantId, ct);
            var activeUsers = await db.TenantUsers.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenantId && x.Status == 1, ct);
            var openInvitations = await db.TenantInvitations.IgnoreQueryFilters()
                .CountAsync(x => x.TenantId == tenantId && x.AcceptedAtUtc == null && x.RevokedAtUtc == null && x.RejectedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow, ct);

            if (userLimit >= 0 && activeUsers + openInvitations >= userLimit)
                throw new BusinessRuleException($"El plan {plan.Name} permite {userLimit} usuario(s). Cambia de plan para reactivar o agregar más usuarios.");

            membership.Status = 1;
            await db.SaveChangesAsync(ct);
        }

        return await GetMemberSummaryAsync(tenantId, memberUserId, ct);
    }

    public async Task<TeamMemberSummary> AssignMemberRoleAsync(Guid memberUserId, Guid roleId, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var membership = await db.TenantUsers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == memberUserId, ct)
            ?? throw new KeyNotFoundException("El usuario no pertenece a este negocio.");

        if (membership.RoleId == OwnerRoleId)
            throw new BusinessRuleException("Para cambiar el rol del administrador actual, utiliza la opción de transferir administración.");

        if (roleId == OwnerRoleId)
            throw new BusinessRuleException("Para asignar el rol de Administrador, utiliza la opción de transferir administración.");

        var validRole = await db.DomainRoles.AsNoTracking()
            .AnyAsync(x => x.Id == roleId && (x.Id == MemberRoleId || (x.TenantId == tenantId && !x.IsSystem)), ct);
        if (!validRole)
            throw new BusinessRuleException("El rol seleccionado no es válido para este negocio.");

        membership.RoleId = roleId;
        await db.SaveChangesAsync(ct);
        return await GetMemberSummaryAsync(tenantId, memberUserId, ct);
    }

    public async Task<TeamMemberSummary> UpdateMemberJobTitleAsync(Guid memberUserId, string? jobTitle, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var exists = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(x => x.TenantId == tenantId && x.UserId == memberUserId, ct);
        if (!exists)
            throw new KeyNotFoundException("El usuario no pertenece a este negocio.");

        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == memberUserId, ct)
            ?? throw new KeyNotFoundException("Usuario no encontrado.");

        user.JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
        await db.SaveChangesAsync(ct);
        return await GetMemberSummaryAsync(tenantId, memberUserId, ct);
    }

    public async Task TransferOwnershipAsync(Guid targetUserId, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var currentUserId = tenantContext.UserId ?? throw new UnauthorizedAccessException("Usuario no autenticado.");

        if (targetUserId == currentUserId)
            throw new BusinessRuleException("Ya eres el administrador actual del negocio.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var currentOwner = await db.TenantUsers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == currentUserId && x.Status == 1 && x.RoleId == OwnerRoleId, ct)
            ?? throw new UnauthorizedAccessException("Solo el administrador actual puede transferir la administración.");

        var targetMember = await db.TenantUsers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == targetUserId, ct)
            ?? throw new KeyNotFoundException("El miembro seleccionado no pertenece a este negocio.");

        if (targetMember.Status != 1)
            throw new BusinessRuleException("Solo puedes transferir la administración a un miembro activo.");

        currentOwner.RoleId = MemberRoleId;
        targetMember.RoleId = OwnerRoleId;

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RevokeInvitationAsync(Guid invitationId, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var invitation = await db.TenantInvitations.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.Id == invitationId && x.TenantId == tenantId, ct)
            ?? throw new KeyNotFoundException("La invitación no existe.");

        if (invitation.AcceptedAtUtc.HasValue || invitation.RevokedAtUtc.HasValue || invitation.RejectedAtUtc.HasValue)
            throw new BusinessRuleException("La invitación ya fue procesada o cancelada.");

        var now = DateTime.UtcNow;
        invitation.RevokedAtUtc = now;
        invitation.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TenantRoleSummary>> GetRolesAsync(CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var roles = await db.DomainRoles.AsNoTracking()
            .Where(x => x.IsSystem || x.TenantId == tenantId)
            .OrderBy(x => x.Code == "OWNER" ? 0 : x.Code == "MEMBER" ? 1 : 2)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);

        var roleIds = roles.Select(x => x.Id).ToList();

        var permissionsByRole = await (from rp in db.RolePermissions.AsNoTracking()
                                       join p in db.Permissions.AsNoTracking() on rp.PermissionId equals p.Id
                                       where roleIds.Contains(rp.RoleId) && p.IsActive
                                       select new { rp.RoleId, p.ModuleCode }).ToListAsync(ct);

        var userCountsByRole = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .GroupBy(x => x.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

        return roles.Select(role =>
        {
            var isOwner = role.Code == "OWNER";
            var isGeneral = role.Code == "MEMBER";
            IReadOnlyList<string> moduleCodes = isOwner || isGeneral
                ? ValidModuleCodes
                : permissionsByRole.Where(p => p.RoleId == role.Id).Select(p => p.ModuleCode).Distinct().OrderBy(x => x).ToArray();

            return new TenantRoleSummary(
                role.Id,
                role.Code,
                role.Name,
                role.IsSystem,
                isOwner,
                isGeneral,
                moduleCodes,
                userCountsByRole.GetValueOrDefault(role.Id, 0));
        }).ToList();
    }

    public async Task<TenantRoleSummary> CreateRoleAsync(SaveTenantRoleRequest request, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("El nombre del rol es obligatorio.");

        var normalizedModules = NormalizeModuleCodes(request.ModuleCodes);
        await EnsureUniqueRoleNameAsync(tenantId, name, null, ct);

        var code = await GenerateUniqueRoleCodeAsync(tenantId, name, ct);
        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = code,
            Name = name,
            Scope = 1,
            IsSystem = false
        };

        db.DomainRoles.Add(role);
        await SetRoleModulePermissionsAsync(role.Id, normalizedModules, ct);
        await db.SaveChangesAsync(ct);

        return new TenantRoleSummary(role.Id, role.Code, role.Name, false, false, false, normalizedModules, 0);
    }

    public async Task<TenantRoleSummary> UpdateRoleAsync(Guid roleId, SaveTenantRoleRequest request, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var role = await db.DomainRoles.SingleOrDefaultAsync(x => x.Id == roleId && (x.IsSystem || x.TenantId == tenantId), ct)
            ?? throw new KeyNotFoundException("El rol no existe.");

        if (role.IsSystem)
            throw new BusinessRuleException("Los roles del sistema (Administrador y General) no se pueden modificar.");

        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("El nombre del rol es obligatorio.");

        var normalizedModules = NormalizeModuleCodes(request.ModuleCodes);
        await EnsureUniqueRoleNameAsync(tenantId, name, roleId, ct);

        role.Name = name;
        var existingPermissions = await db.RolePermissions.Where(x => x.RoleId == roleId).ToListAsync(ct);
        db.RolePermissions.RemoveRange(existingPermissions);
        await SetRoleModulePermissionsAsync(role.Id, normalizedModules, ct);
        await db.SaveChangesAsync(ct);

        var assignedCount = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && x.RoleId == roleId, ct);

        return new TenantRoleSummary(role.Id, role.Code, role.Name, false, false, false, normalizedModules, assignedCount);
    }

    public async Task DeleteRoleAsync(Guid roleId, CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var role = await db.DomainRoles.SingleOrDefaultAsync(x => x.Id == roleId && (x.IsSystem || x.TenantId == tenantId), ct)
            ?? throw new KeyNotFoundException("El rol no existe.");

        if (role.IsSystem)
            throw new BusinessRuleException("Los roles del sistema no se pueden eliminar.");

        var hasUsers = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(x => x.TenantId == tenantId && x.RoleId == roleId, ct);
        if (hasUsers)
            throw new BusinessRuleException("No puedes eliminar este rol porque tiene usuarios asignados. Reasígnalos primero a otro rol.");

        var hasInvitations = await db.TenantInvitations.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(x => x.TenantId == tenantId && x.RoleId == roleId && x.AcceptedAtUtc == null && x.RevokedAtUtc == null && x.RejectedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow, ct);
        if (hasInvitations)
            throw new BusinessRuleException("No puedes eliminar este rol porque tiene invitaciones pendientes asignadas.");

        var existingPermissions = await db.RolePermissions.Where(x => x.RoleId == roleId).ToListAsync(ct);
        db.RolePermissions.RemoveRange(existingPermissions);
        db.DomainRoles.Remove(role);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TenantRoleSummary>> SeedSuggestedRolesAsync(CancellationToken ct)
    {
        var tenantId = EnsureOwnerTenant();
        var existingNames = await db.DomainRoles.AsNoTracking()
            .Where(x => x.IsSystem || x.TenantId == tenantId)
            .Select(x => x.Name)
            .ToListAsync(ct);

        var existingSet = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var addedAny = false;

        foreach (var (name, modules) in SuggestedRoles)
        {
            if (existingSet.Contains(name)) continue;

            var code = await GenerateUniqueRoleCodeAsync(tenantId, name, ct);
            var role = new Role
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Code = code,
                Name = name,
                Scope = 1,
                IsSystem = false
            };
            db.DomainRoles.Add(role);
            await SetRoleModulePermissionsAsync(role.Id, modules, ct);
            existingSet.Add(name);
            addedAny = true;
        }

        if (addedAny)
            await db.SaveChangesAsync(ct);

        return await GetRolesAsync(ct);
    }

    private Guid EnsureOwnerTenant()
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        if (!tenantContext.IsTenantOwner && !tenantContext.IsPlatformAdmin)
            throw new UnauthorizedAccessException("Solo el administrador del negocio puede gestionar el equipo y los roles.");
        return tenantId;
    }

    private async Task<TeamMemberSummary> GetMemberSummaryAsync(Guid tenantId, Guid memberUserId, CancellationToken ct) =>
        await (from tu in db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
               join u in db.Users.AsNoTracking() on tu.UserId equals u.Id
               join r in db.DomainRoles.AsNoTracking() on tu.RoleId equals r.Id
               where tu.TenantId == tenantId && tu.UserId == memberUserId
               select new TeamMemberSummary(
                   u.Id,
                   u.DisplayName,
                   u.Email ?? string.Empty,
                   u.PhoneNumber,
                   u.JobTitle,
                   r.Id,
                   r.Code,
                   r.Name,
                   r.Code == "OWNER",
                   tu.Status == 1,
                   tu.JoinedAtUtc)).SingleAsync(ct);

    private async Task<(SubscriptionPlan Plan, int UserLimit)> GetEffectivePlanAsync(Guid tenantId, CancellationToken ct)
    {
        if (await entitlements.IsPlatformAdminTenantAsync(tenantId, ct))
        {
            var now = DateTime.UtcNow;
            var premium = await db.SubscriptionPlans.AsNoTracking()
                .Where(x => x.Code == "PREMIUM" && x.IsPublished && x.EffectiveFromUtc <= now && (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > now))
                .OrderByDescending(x => x.Version)
                .FirstOrDefaultAsync(ct)
                ?? await db.SubscriptionPlans.AsNoTracking()
                    .Where(x => x.Code == "PREMIUM")
                    .OrderByDescending(x => x.Version)
                    .FirstAsync(ct);
            return (premium, premium.UserLimit);
        }

        var access = await entitlements.GetPremiumAccessStateAsync(tenantId, ct);
        var plan = access.HasAccess
            ? await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                     join candidate in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals candidate.Id
                     where subscription.TenantId == tenantId && subscription.Status == SubscriptionStatus.Active && !candidate.IsFree
                     orderby subscription.StartedAtUtc descending, subscription.CreatedAtUtc descending
                     select candidate).FirstOrDefaultAsync(ct)
            : null;

        plan ??= await db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.IsFree && x.Code == "FREE" && x.IsPublished && x.EffectiveFromUtc <= DateTime.UtcNow && (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > DateTime.UtcNow))
            .OrderByDescending(x => x.Version)
            .FirstAsync(ct);
        return (plan, plan.UserLimit);
    }

    private static string[] NormalizeModuleCodes(IReadOnlyList<string>? moduleCodes)
    {
        if (moduleCodes is null || moduleCodes.Count == 0) return [];
        var normalized = moduleCodes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToArray();

        var invalid = normalized.FirstOrDefault(x => !ValidModuleCodes.Contains(x, StringComparer.OrdinalIgnoreCase));
        if (invalid is not null)
            throw new BusinessRuleException($"El módulo '{invalid}' no es válido.");

        return normalized;
    }

    private async Task SetRoleModulePermissionsAsync(Guid roleId, IReadOnlyList<string> moduleCodes, CancellationToken ct)
    {
        if (moduleCodes.Count == 0) return;
        var permissions = await db.Permissions.AsNoTracking()
            .Where(x => x.IsActive && moduleCodes.Contains(x.ModuleCode))
            .Select(x => x.Id)
            .ToListAsync(ct);

        foreach (var permissionId in permissions)
            db.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = permissionId });
    }

    private async Task EnsureUniqueRoleNameAsync(Guid tenantId, string name, Guid? excludeRoleId, CancellationToken ct)
    {
        var exists = await db.DomainRoles.AsNoTracking()
            .AnyAsync(x => (x.IsSystem || x.TenantId == tenantId) && x.Id != excludeRoleId && x.Name.ToLower() == name.ToLower(), ct);
        if (exists)
            throw new BusinessRuleException($"Ya existe un rol con el nombre '{name}'.");
    }

    private async Task<string> GenerateUniqueRoleCodeAsync(Guid tenantId, string name, CancellationToken ct)
    {
        var normalized = name.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
        }
        var baseCode = sb.ToString().Trim('_');
        if (string.IsNullOrWhiteSpace(baseCode)) baseCode = "ROL";
        if (baseCode.Length > 60) baseCode = baseCode[..60];

        var candidate = baseCode;
        var suffix = 2;
        while (await db.DomainRoles.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.Code == candidate, ct)
               || db.DomainRoles.Local.Any(x => x.TenantId == tenantId && x.Code == candidate))
        {
            candidate = $"{baseCode}_{suffix++}";
        }
        return candidate;
    }
}
