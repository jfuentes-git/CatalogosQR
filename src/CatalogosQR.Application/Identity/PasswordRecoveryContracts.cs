using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Identity;

public sealed record ForgotPasswordRequest(
    [Required, EmailAddress, MaxLength(254)] string Email);

public sealed record ForgotPasswordResult(string Message);

public sealed record ResetPasswordRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(2048)] string Token,
    [Required, MinLength(10), MaxLength(100)] string NewPassword);

public sealed record ResetPasswordResult(string Message);

public interface IEmailSenderService
{
    bool IsConfigured { get; }
    Task SendAsync(string toEmail, string subject, string htmlBody, string textBody, CancellationToken cancellationToken);
}

public interface IPasswordRecoveryService
{
    Task<ForgotPasswordResult> RequestResetAsync(ForgotPasswordRequest request, string? requestOrigin, CancellationToken cancellationToken);
    Task<ResetPasswordResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
}
