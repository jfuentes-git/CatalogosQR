using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogosQR.Infrastructure.Email;

public sealed class SmtpEmailSenderService(
    IOptions<SmtpEmailOptions> options,
    ILogger<SmtpEmailSenderService> logger) : IEmailSenderService
{
    public bool IsConfigured => options.Value.IsConfigured;

    public async Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken)
    {
        var cfg = options.Value;
        if (!cfg.IsConfigured)
        {
            throw new BusinessRuleException(
                "El servicio de correo SMTP no está configurado en el servidor. Configura la sección Smtp (Host, Port, Username, Password y FromEmail) en User Secrets o variables de entorno.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(cfg.FromEmail.Trim(), string.IsNullOrWhiteSpace(cfg.FromName) ? "CatálogosQR" : cfg.FromName.Trim(), Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true
        };

        message.To.Add(new MailAddress(toEmail.Trim()));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(textBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

        using var client = new SmtpClient(cfg.Host.Trim(), cfg.Port)
        {
            EnableSsl = cfg.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };

        if (!string.IsNullOrWhiteSpace(cfg.Username))
        {
            client.Credentials = new NetworkCredential(cfg.Username.Trim(), cfg.Password);
        }

        try
        {
            await client.SendMailAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error al enviar correo SMTP a través de {Host}:{Port}.", cfg.Host, cfg.Port);
            throw new BusinessRuleException(
                "No fue posible enviar el correo de recuperación en este momento. Verifica la configuración SMTP o intenta nuevamente más tarde.");
        }
    }
}
