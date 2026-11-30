using System.Net;
using System.Text;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Identity;
using CatalogosQR.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogosQR.Infrastructure.Identity;

public sealed class PasswordRecoveryService(
    UserManager<ApplicationUser> userManager,
    IEmailSenderService emailSender,
    IOptions<SmtpEmailOptions> smtpOptions,
    IConfiguration configuration,
    ILogger<PasswordRecoveryService> logger) : IPasswordRecoveryService
{
    private const string GenericSentMessage =
        "Si existe una cuenta registrada con ese correo electrónico, te enviamos un enlace para restablecer tu contraseña. Revisa tu bandeja de entrada y la carpeta de correo no deseado.";

    public async Task<ForgotPasswordResult> RequestResetAsync(
        ForgotPasswordRequest request,
        string? requestOrigin,
        CancellationToken cancellationToken)
    {
        var email = (request.Email ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(email))
            throw new BusinessRuleException("Ingresa un correo electrónico válido.");

        if (!emailSender.IsConfigured)
        {
            throw new BusinessRuleException(
                "El envío de correos SMTP aún no está configurado en el servidor. Configura las credenciales SMTP o contacta a soporte técnico.");
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            // No revelar si el correo existe o no en la base de datos.
            return new ForgotPasswordResult(GenericSentMessage);
        }

        var rawToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
        var baseUrl = ResolveFrontendBaseUrl(requestOrigin);
        var resetUrl = $"{baseUrl}/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(encodedToken)}";

        var greeting = string.IsNullOrWhiteSpace(user.DisplayName)
            ? "Hola"
            : $"Hola, {WebUtility.HtmlEncode(user.DisplayName.Trim())}";

        var htmlBody = $"""
            <!DOCTYPE html>
            <html lang="es">
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background:#f8fbfa; color:#183b43; padding:24px;">
              <div style="max-width:540px; margin:0 auto; background:#ffffff; border:1px solid #dce8e4; border-radius:14px; padding:28px;">
                <p style="font-size:12px; font-weight:800; letter-spacing:0.12em; color:#0b8375; margin:0 0 8px;">CATÁLOGOSQR</p>
                <h1 style="font-size:22px; margin:0 0 12px; color:#183b43;">Restablece tu contraseña</h1>
                <p style="font-size:14px; line-height:1.6; color:#4f666a;">{greeting}, recibimos una solicitud para cambiar la contraseña de tu cuenta en CatálogosQR.</p>
                <p style="margin:22px 0;">
                  <a href="{resetUrl}" style="display:inline-block; background:#0b8375; color:#ffffff; text-decoration:none; font-weight:700; font-size:14px; padding:12px 20px; border-radius:9px;">Crear nueva contraseña</a>
                </p>
                <p style="font-size:12px; line-height:1.6; color:#6d8084;">Si el botón no funciona, copia y pega este enlace en tu navegador:<br><a href="{resetUrl}" style="color:#0b8375; word-break:break-all;">{resetUrl}</a></p>
                <hr style="border:0; border-top:1px solid #edf3f1; margin:20px 0;">
                <p style="font-size:12px; color:#809296; margin:0;">Si tú no solicitaste este cambio, puedes ignorar este correo de forma segura; tu contraseña actual no se modificará.</p>
              </div>
            </body>
            </html>
            """;

        var textBody = $"""
            CatálogosQR - Restablece tu contraseña

            Recibimos una solicitud para cambiar la contraseña de tu cuenta.
            Abre el siguiente enlace para definir una nueva contraseña:
            {resetUrl}

            Si tú no solicitaste este cambio, ignora este mensaje.
            """;

        await emailSender.SendAsync(email, "Restablece tu contraseña · CatálogosQR", htmlBody, textBody, cancellationToken);
        logger.LogInformation("Correo de recuperación de contraseña enviado para el usuario {UserId}.", user.Id);

        return new ForgotPasswordResult(GenericSentMessage);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var email = (request.Email ?? string.Empty).Trim();
        var encodedToken = (request.Token ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(encodedToken))
            throw new BusinessRuleException("El enlace de recuperación es inválido o está incompleto.");

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
            throw new BusinessRuleException("El enlace de recuperación es inválido o ha expirado. Solicita uno nuevo.");

        string rawToken;
        try
        {
            rawToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));
        }
        catch (FormatException)
        {
            throw new BusinessRuleException("El token de recuperación no es válido o está dañado. Solicita un nuevo enlace.");
        }

        var result = await userManager.ResetPasswordAsync(user, rawToken, request.NewPassword);
        if (!result.Succeeded)
        {
            var tokenInvalid = result.Errors.Any(e => e.Code.Contains("Token", StringComparison.OrdinalIgnoreCase));
            if (tokenInvalid)
                throw new BusinessRuleException("El enlace de recuperación ya expiró o fue utilizado. Solicita uno nuevo.");

            throw new IdentityValidationException(result.Errors.Select(e => e.Description).ToArray());
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            await userManager.SetLockoutEndDateAsync(user, null);
            await userManager.ResetAccessFailedCountAsync(user);
        }

        return new ResetPasswordResult("Tu contraseña se actualizó correctamente. Ya puedes iniciar sesión con tu nueva clave.");
    }

    private string ResolveFrontendBaseUrl(string? requestOrigin)
    {
        var configured = smtpOptions.Value.FrontendBaseUrl;
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.Trim().TrimEnd('/');

        if (!string.IsNullOrWhiteSpace(requestOrigin) && Uri.TryCreate(requestOrigin.Trim(), UriKind.Absolute, out var originUri))
            return originUri.GetLeftPart(UriPartial.Authority).TrimEnd('/');

        var publicBase = configuration["PublicCatalogBaseUrl"];
        if (!string.IsNullOrWhiteSpace(publicBase))
            return publicBase.Trim().TrimEnd('/');

        return "http://localhost:4200";
    }
}
