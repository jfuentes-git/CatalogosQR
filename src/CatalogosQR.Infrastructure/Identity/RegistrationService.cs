using System.Globalization;
using System.Text;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Identity;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Domain.Tenancy;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Identity;

public sealed
    class RegistrationService(CatalogosQrDbContext db, UserManager<ApplicationUser> users) : IRegistrationService
{
    private static readonly Guid OwnerRoleId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    public async Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var existingUser = await users.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            var alreadyBelongsToBusiness = await db.TenantUsers.IgnoreQueryFilters().AnyAsync(x => x.UserId == existingUser.Id && x.Status == 1, cancellationToken);
            throw new BusinessRuleException(alreadyBelongsToBusiness
                ? "Este correo ya está dado de alta en un negocio. Inicia sesión; no es posible crearle otro tenant."
                : "Este correo ya tiene una cuenta en CatálogosQR. Inicia sesión para continuar.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = email, Email = email,
            DisplayName = request.DisplayName.Trim(), IsPlatformAdmin = false, EmailConfirmed = false
        };
        var userResult = await users.CreateAsync(user, request.Password);
        if (!userResult.Succeeded)
            throw new IdentityValidationException(userResult.Errors.Select(e => e.Description).ToArray());

        var freePlan = await db.SubscriptionPlans.SingleOrDefaultAsync(x => x.Code == "FREE" && x.IsPublished, cancellationToken)
            ?? throw new InvalidOperationException("No existe un plan gratuito publicado.");
        var tenant = new Tenant();
        var business = new Business { Id = Guid.NewGuid(), TenantId = tenant.Id, Name = request.BusinessName.Trim(), Slug = await CreateUniqueSlugAsync(request.BusinessName, cancellationToken) };
        var subscription = new Subscription
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, SubscriptionPlanId = freePlan.Id,
            PlanCode = freePlan.Code, PlanVersion = freePlan.Version, PriceSnapshot = freePlan.Price,
            ActivationPriceSnapshot = freePlan.ActivationPrice, Currency = freePlan.Currency,
            BillingPeriod = freePlan.BillingPeriod, Status = SubscriptionStatus.Active,
            StartedAtUtc = DateTime.UtcNow, CurrentPeriodStartUtc = DateTime.UtcNow, Source = 0
        };
        db.Tenants.Add(tenant);
        db.Businesses.Add(business);
        db.TenantUsers.Add(new TenantUser { TenantId = tenant.Id, UserId = user.Id, RoleId = OwnerRoleId, Status = 1, JoinedAtUtc = DateTime.UtcNow });
        db.Subscriptions.Add(subscription);
        db.SubscriptionHistory.Add(new SubscriptionHistory
        {
            TenantId = tenant.Id, SubscriptionId = subscription.Id, EventType = 0,
            ToStatus = SubscriptionStatus.Active, ActorUserId = user.Id, Reason = "Asignación automática del plan gratuito.", EffectiveAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RegisterResult(user.Id, tenant.Id, tenant.Key, business.Slug, subscription.Id);
    }

    private async Task<string> CreateUniqueSlugAsync(string name, CancellationToken cancellationToken)
    {
        var normalized = name.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-');
        }
        var baseSlug = string.Join('-', builder.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (baseSlug.Length > 80) baseSlug = baseSlug[..80].TrimEnd('-');
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "negocio";
        var slug = baseSlug;
        var suffix = 2;
        while (await db.Businesses.IgnoreQueryFilters().AnyAsync(x => x.Slug == slug, cancellationToken))
            slug = $"{baseSlug}-{suffix++}";
        return slug;
    }
}

public sealed class IdentityValidationException(IReadOnlyCollection<string> errors) : Exception("No se pudo crear la cuenta.")
{
    public IReadOnlyCollection<string> Errors { get; } = errors;
}
