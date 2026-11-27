using System.Data;
using System.Security.Cryptography;
using System.Text;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Identity;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Domain.Tenancy;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Identity;

public sealed class TenantInvitationService(
    CatalogosQrDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext,
    IEntitlementService entitlements) : ITenantInvitationService
{
    private static readonly Guid MemberRoleId = Guid.Parse("20000000-0000-0000-0000-000000000002");

    public async Task<TenantInvitationResult> CreateAsync(CreateTenantInvitationRequest request, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");
        var userId = tenantContext.UserId ?? throw new UnauthorizedAccessException();
        var isOwner = await (from membership in db.TenantUsers.AsNoTracking()
                             join role in db.DomainRoles.AsNoTracking() on membership.RoleId equals role.Id
                             where membership.TenantId == tenantId && membership.UserId == userId && membership.Status == 1 && role.Code == "OWNER"
                             select membership.UserId).AnyAsync(ct);
        if (!isOwner) throw new UnauthorizedAccessException("Solo el propietario puede invitar usuarios.");

        var email = request.Email.Trim();
        var normalizedEmail = users.NormalizeEmail(email) ?? email.ToUpperInvariant();
        var existingUser = await users.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            var activeTenantIds = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.UserId == existingUser.Id && x.Status == 1)
                .Select(x => x.TenantId).ToListAsync(ct);
            if (activeTenantIds.Any(x => x != tenantId))
                throw new BusinessRuleException("Este correo ya está dado de alta en otro negocio, por lo tanto no es posible darlo de alta nuevamente.");
            if (activeTenantIds.Contains(tenantId))
                throw new BusinessRuleException("Esta cuenta ya pertenece a este negocio.");
        }
        if (await db.TenantInvitations.IgnoreQueryFilters().AnyAsync(x => x.TenantId == tenantId && x.Email.ToUpper() == normalizedEmail && x.AcceptedAtUtc == null && x.RevokedAtUtc == null && x.RejectedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow, ct))
            throw new BusinessRuleException("Ya existe una invitación vigente para ese correo.");

        var (plan, userLimit) = await GetEffectivePlanAsync(tenantId, ct);
        var activeUsers = await db.TenantUsers.CountAsync(x => x.TenantId == tenantId && x.Status == 1, ct);
        var openInvitations = await db.TenantInvitations.CountAsync(x => x.TenantId == tenantId && x.AcceptedAtUtc == null && x.RevokedAtUtc == null && x.RejectedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow, ct);
        if (userLimit >= 0 && activeUsers + openInvitations >= userLimit)
            throw new BusinessRuleException($"El plan {plan.Name} permite {userLimit} usuario(s). Cambia de plan para invitar a más personas.");

        var targetRoleId = MemberRoleId;
        if (request.RoleId.HasValue && request.RoleId.Value != MemberRoleId)
        {
            var customRole = await db.DomainRoles.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == request.RoleId.Value && x.TenantId == tenantId && !x.IsSystem, ct);
            if (customRole is null)
                throw new BusinessRuleException("El rol seleccionado no es válido para este negocio.");
            targetRoleId = customRole.Id;
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var invitation = new TenantInvitation
        {
            TenantId = tenantId, Email = email, TokenHash = HashToken(token), RoleId = targetRoleId,
            InvitedByUserId = userId, ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
        };
        db.TenantInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);
        return new TenantInvitationResult(invitation.Id, email, token, invitation.ExpiresAtUtc, userLimit, activeUsers);
    }

    public async Task<TenantInvitationAccepted> AcceptAsync(AcceptTenantInvitationRequest request, CancellationToken ct)
    {
        var tokenHash = HashToken(request.Token.Trim());
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invitation = await db.TenantInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TokenHash == tokenHash, ct)
            ?? throw new KeyNotFoundException("La invitación no existe o el enlace no es válido.");
        if (invitation.AcceptedAtUtc.HasValue || invitation.RevokedAtUtc.HasValue || invitation.RejectedAtUtc.HasValue || invitation.ExpiresAtUtc <= now)
            throw new BusinessRuleException("La invitación ya se utilizó o venció.");
        if (!string.Equals(invitation.Email, request.Email.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("El correo no coincide con el destinatario de la invitación.");
        var existingUser = await users.FindByEmailAsync(request.Email.Trim());
        if (existingUser is not null)
        {
            var activeTenantIds = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.UserId == existingUser.Id && x.Status == 1)
                .Select(x => x.TenantId).ToListAsync(ct);
            if (activeTenantIds.Any(x => x != invitation.TenantId))
                throw new BusinessRuleException("Este correo ya está dado de alta en otro negocio. Inicia sesión con esa cuenta; no es posible darla de alta nuevamente.");
            if (activeTenantIds.Contains(invitation.TenantId))
                throw new BusinessRuleException("Esta cuenta ya pertenece al negocio invitante.");
            throw new BusinessRuleException("Este correo ya tiene una cuenta. Inicia sesión para aceptar la invitación desde el panel.");
        }

        var (plan, userLimit) = await GetEffectivePlanAsync(invitation.TenantId, ct);
        var activeUsers = await db.TenantUsers.IgnoreQueryFilters().CountAsync(x => x.TenantId == invitation.TenantId && x.Status == 1, ct);
        if (userLimit >= 0 && activeUsers >= userLimit)
            throw new BusinessRuleException($"El negocio alcanzó el límite de {userLimit} usuario(s) del plan {plan.Name}. El propietario debe cambiar de plan antes de aceptar otra invitación.");

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = invitation.Email, Email = invitation.Email,
            DisplayName = request.DisplayName.Trim(), IsPlatformAdmin = false, EmailConfirmed = true
        };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded) throw new IdentityValidationException(result.Errors.Select(x => x.Description).ToArray());
        db.TenantUsers.Add(new TenantUser { TenantId = invitation.TenantId, UserId = user.Id, RoleId = invitation.RoleId, Status = 1, JoinedAtUtc = now });
        invitation.AcceptedAtUtc = now; invitation.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new TenantInvitationAccepted(user.Id, invitation.TenantId, now);
    }

    public async Task<TenantInvitationAccepted> AcceptForExistingUserAsync(string token, Guid userId, CancellationToken ct)
    {
        var tokenHash = HashToken(token.Trim());
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invitation = await db.TenantInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TokenHash == tokenHash, ct)
            ?? throw new KeyNotFoundException("La invitación no existe o el enlace no es válido.");
        var result = await AcceptForExistingUserAsync(invitation, userId, now, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<IReadOnlyList<PendingTenantInvitation>> GetPendingForUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(user.NormalizedEmail)) return [];

        var hasActiveMembership = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(x => x.UserId == userId && x.Status == 1, ct);
        if (hasActiveMembership) return [];

        var now = DateTime.UtcNow;
        return await (from invitation in db.TenantInvitations.IgnoreQueryFilters().AsNoTracking()
                      join business in db.Businesses.IgnoreQueryFilters().AsNoTracking() on invitation.TenantId equals business.TenantId
                      where invitation.Email.ToUpper() == user.NormalizedEmail
                            && invitation.AcceptedAtUtc == null && invitation.RevokedAtUtc == null
                            && invitation.RejectedAtUtc == null && invitation.ExpiresAtUtc > now
                      orderby invitation.CreatedAtUtc descending
                      select new PendingTenantInvitation(invitation.Id, business.Name, invitation.CreatedAtUtc, invitation.ExpiresAtUtc))
            .ToListAsync(ct);
    }

    public async Task<TenantInvitationAccepted> AcceptPendingAsync(Guid invitationId, Guid userId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var invitation = await db.TenantInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == invitationId, ct)
            ?? throw new KeyNotFoundException("La invitación no existe o ya no está disponible.");
        var result = await AcceptForExistingUserAsync(invitation, userId, now, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task RejectPendingAsync(Guid invitationId, Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedAccessException();
        var now = DateTime.UtcNow;
        var invitation = await db.TenantInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == invitationId, ct)
            ?? throw new KeyNotFoundException("La invitación no existe o ya no está disponible.");
        if (!string.Equals(invitation.Email, user.Email, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException();
        if (invitation.AcceptedAtUtc.HasValue || invitation.RevokedAtUtc.HasValue || invitation.RejectedAtUtc.HasValue || invitation.ExpiresAtUtc <= now)
            throw new BusinessRuleException("La invitación ya se utilizó o venció.");
        if (await db.TenantUsers.IgnoreQueryFilters().AnyAsync(x => x.UserId == userId && x.Status == 1, ct))
            throw new BusinessRuleException("Esta cuenta ya está asociada a un negocio y no tiene invitaciones pendientes para aceptar.");
        invitation.RejectedAtUtc = now;
        invitation.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
    }

    private async Task<TenantInvitationAccepted> AcceptForExistingUserAsync(TenantInvitation invitation, Guid userId, DateTime now, CancellationToken ct)
    {
        if (invitation.AcceptedAtUtc.HasValue || invitation.RevokedAtUtc.HasValue || invitation.RejectedAtUtc.HasValue || invitation.ExpiresAtUtc <= now)
            throw new BusinessRuleException("La invitación ya se utilizó o venció.");
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedAccessException();
        if (!string.Equals(invitation.Email, user.Email, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Inicia sesión con el correo destinatario de esta invitación.");
        var activeTenantIds = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.UserId == userId && x.Status == 1)
            .Select(x => x.TenantId).ToListAsync(ct);
        if (activeTenantIds.Any(x => x != invitation.TenantId))
            throw new BusinessRuleException("Esta cuenta ya está dada de alta en otro negocio. No es posible asociarla a otro tenant.");
        if (activeTenantIds.Contains(invitation.TenantId))
            throw new BusinessRuleException("Esta cuenta ya pertenece al negocio invitante.");

        var (plan, userLimit) = await GetEffectivePlanAsync(invitation.TenantId, ct);
        var activeUsers = await db.TenantUsers.IgnoreQueryFilters().CountAsync(x => x.TenantId == invitation.TenantId && x.Status == 1, ct);
        if (userLimit >= 0 && activeUsers >= userLimit)
            throw new BusinessRuleException($"El negocio alcanzó el límite de {userLimit} usuario(s) del plan {plan.Name}.");

        var priorMembership = await db.TenantUsers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == invitation.TenantId && x.UserId == userId, ct);
        if (priorMembership is null)
            db.TenantUsers.Add(new TenantUser { TenantId = invitation.TenantId, UserId = user.Id, RoleId = invitation.RoleId, Status = 1, JoinedAtUtc = now });
        else
        {
            priorMembership.RoleId = invitation.RoleId;
            priorMembership.Status = 1;
            priorMembership.JoinedAtUtc = now;
        }
        invitation.AcceptedAtUtc = now;
        invitation.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        return new TenantInvitationAccepted(user.Id, invitation.TenantId, now);
    }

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
        var plan = 
        access.HasAccess
            ? await (from subscription in db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
                     join candidate in db.SubscriptionPlans.AsNoTracking() on subscription.SubscriptionPlanId equals candidate.Id
                     where subscription.TenantId == tenantId && subscription.Status == SubscriptionStatus.Active && !candidate.IsFree
                     orderby subscription.StartedAtUtc descending, subscription.CreatedAtUtc descending
                     select candidate).FirstOrDefaultAsync(ct)
            : null;
            
        plan ??= await db.SubscriptionPlans.AsNoTracking().Where(x => x.IsFree && x.Code == "FREE" && x.IsPublished && x.EffectiveFromUtc <= DateTime.UtcNow && (!x.EffectiveToUtc.HasValue || x.EffectiveToUtc > DateTime.UtcNow)).OrderByDescending(x => x.Version).FirstAsync(ct);
        return (plan, plan.UserLimit);
    }

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
