using System.Net;
using System.Security;
using System.Text.RegularExpressions;
using CatalogosQR.Application.Catalogs;
using CatalogosQR.Domain.Catalog;
using CatalogosQR.Domain.Shared;
using CatalogosQR.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using Microsoft.Extensions.Configuration;

namespace CatalogosQR.Infrastructure.Catalogs;

public sealed class QrCodeService(CatalogosQrDbContext db, IConfiguration configuration, IImageStorage storage) : IQrCodeService
{
    public async Task<string> GetCatalogQrSvgAsync(string slug, string? baseUrl = null, CancellationToken ct = default)
    {
        var publicBaseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? configuration["PublicCatalogBaseUrl"] : baseUrl)?.TrimEnd('/')
            ?? throw new InvalidOperationException("Falta configurar PublicCatalogBaseUrl.");

        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri) || !IsValidHost(baseUri))
            throw new InvalidOperationException("PublicCatalogBaseUrl debe ser HTTPS o una dirección local válida.");

        var catalog = await db.Catalogs.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug && x.Status == CatalogStatus.Published, ct)
            ?? throw new KeyNotFoundException("Catálogo público no encontrado.");

        var business = await db.Businesses.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(b => b.TenantId == catalog.TenantId, ct);
        var design = await db.CatalogDesigns.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(d => d.CatalogId == catalog.Id && d.TenantId == catalog.TenantId, ct);
        var qr = await db.QrConfigurations.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.CatalogId == catalog.Id && x.TenantId == catalog.TenantId && x.IsActive, ct);

        var url = $"{publicBaseUrl}/{Uri.EscapeDataString(slug)}";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.H);
        var qrSvg = new SvgQRCode(data).GetGraphic(8, "#111111", "#ffffff", true);

        var widthMatch = Regex.Match(qrSvg, @"width=""(\d+)""", RegexOptions.IgnoreCase);
        var heightMatch = Regex.Match(qrSvg, @"height=""(\d+)""", RegexOptions.IgnoreCase);
        var qrWidth = widthMatch.Success ? int.Parse(widthMatch.Groups[1].Value) : 360;
        var qrHeight = heightMatch.Success ? int.Parse(heightMatch.Groups[1].Value) : 360;
        var qrViewBox = $"0 0 {qrWidth} {qrHeight}";

        var innerMatch = Regex.Match(qrSvg, @"<svg[^>]*>(.*?)</svg>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var innerQrContent = innerMatch.Success ? innerMatch.Groups[1].Value : qrSvg;

        var primaryColor = IsValidHexColor(design?.PrimaryColor) ? design!.PrimaryColor : "#118477";
        var rawBrandName = !string.IsNullOrWhiteSpace(design?.BrandName) ? design.BrandName : (!string.IsNullOrWhiteSpace(business?.Name) ? business.Name : catalog.Name);
        var brandName = SecurityElement.Escape(rawBrandName) ?? "Mi Negocio";

        var displayUrl = url.Replace("https://", "", StringComparison.OrdinalIgnoreCase)
                            .Replace("http://", "", StringComparison.OrdinalIgnoreCase)
                            .TrimEnd('/');
        var safeDisplayUrl = SecurityElement.Escape(displayUrl);

        string? logoDataUri = null;
        if (design?.LogoAssetId is not null)
        {
            var logoAsset = await db.CatalogAssets.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == design.LogoAssetId && a.TenantId == catalog.TenantId && a.ArchivedAtUtc == null, ct);
            if (logoAsset != null)
            {
                try
                {
                    await using var stream = await storage.OpenReadAsync(logoAsset.StorageKey, ct);
                    using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms, ct);
                    var bytes = ms.ToArray();
                    if (bytes.Length > 0)
                    {
                        var ctHeader = string.IsNullOrWhiteSpace(logoAsset.ContentType) ? "image/png" : logoAsset.ContentType;
                        logoDataUri = $"data:{ctHeader};base64,{Convert.ToBase64String(bytes)}";
                    }
                }
                catch
                {
                    // Fallback to monogram
                }
            }
        }

        var initials = GetInitials(rawBrandName);
        var pillWidth = Math.Clamp(displayUrl.Length * 12 + 64, 280, 440);
        var pillX = (600 - pillWidth) / 2;
        var titleFontSize = rawBrandName.Length > 28 ? 26 : (rawBrandName.Length > 18 ? 32 : 38);
        var watermark = SecurityElement.Escape(qr?.WatermarkText) ?? "CatálogosQR";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine(@"<svg xmlns=""http://www.w3.org/2000/svg"" xmlns:xlink=""http://www.w3.org/1999/xlink"" viewBox=""0 0 600 1050"" width=""600"" height=""1050"">");
        sb.AppendLine(@"  <defs>");
        sb.AppendLine(@"    <filter id=""card-shadow"" x=""-10%"" y=""-5%"" width=""120%"" height=""115%"">");
        sb.AppendLine(@"      <feDropShadow dx=""0"" dy=""18"" stdDeviation=""24"" flood-color=""#000000"" flood-opacity=""0.18"" />");
        sb.AppendLine(@"    </filter>");
        sb.AppendLine(@"    <filter id=""avatar-shadow"" x=""-20%"" y=""-20%"" width=""140%"" height=""140%"">");
        sb.AppendLine(@"      <feDropShadow dx=""0"" dy=""8"" stdDeviation=""12"" flood-color=""#000000"" flood-opacity=""0.22"" />");
        sb.AppendLine(@"    </filter>");
        sb.AppendLine(@"    <clipPath id=""avatar-clip"">");
        sb.AppendLine(@"      <circle cx=""300"" cy=""125"" r=""52"" />");
        sb.AppendLine(@"    </clipPath>");
        sb.AppendLine(@"  </defs>");

        // Background
        sb.AppendLine($@"  <rect width=""600"" height=""1050"" fill=""{primaryColor}"" />");
        sb.AppendLine(@"  <circle cx=""-20"" cy=""180"" r=""220"" fill=""rgba(255,255,255,0.04)"" />");
        sb.AppendLine(@"  <circle cx=""620"" cy=""80"" r=""180"" fill=""rgba(255,255,255,0.04)"" />");
        sb.AppendLine(@"  <circle cx=""640"" cy=""950"" r=""260"" fill=""rgba(255,255,255,0.05)"" />");
        sb.AppendLine(@"  <circle cx=""-40"" cy=""920"" r=""160"" fill=""rgba(255,255,255,0.03)"" />");

        // Top Section: Avatar / Logo
        sb.AppendLine(@"  <circle cx=""300"" cy=""125"" r=""58"" fill=""#ffffff"" filter=""url(#avatar-shadow)"" />");
        if (!string.IsNullOrEmpty(logoDataUri))
        {
            sb.AppendLine($@"  <image href=""{logoDataUri}"" x=""248"" y=""73"" width=""104"" height=""104"" clip-path=""url(#avatar-clip)"" preserveAspectRatio=""xMidYMid slice"" />");
        }
        else
        {
            sb.AppendLine(@"  <circle cx=""300"" cy=""125"" r=""52"" fill=""#ffffff"" />");
            sb.AppendLine($@"  <text x=""300"" y=""139"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-weight=""900"" font-size=""40"" fill=""{primaryColor}"">{initials}</text>");
        }

        // Business Name & Subtitle
        sb.AppendLine($@"  <text x=""300"" y=""228"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-weight=""850"" font-size=""{titleFontSize}"" fill=""#ffffff"" letter-spacing=""-0.5"">{brandName}</text>");
        sb.AppendLine(@"  <text x=""300"" y=""268"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-weight=""500"" font-size=""21"" fill=""#ffffff"" opacity=""0.95"">Mira todo nuestro catálogo</text>");

        // Center White Card
        sb.AppendLine(@"  <rect x=""55"" y=""315"" width=""490"" height=""625"" rx=""36"" ry=""36"" fill=""#ffffff"" filter=""url(#card-shadow)"" />");

        // QR Code inside card
        sb.AppendLine($@"  <svg x=""110"" y=""345"" width=""380"" height=""380"" viewBox=""{qrViewBox}"">");
        sb.AppendLine(innerQrContent);
        sb.AppendLine(@"  </svg>");

        // Center badge inside the QR: notebook / menu card ("carta / cuadernito") with CQ initials and clean white isolation halo
        sb.AppendLine(@"  <rect x=""272"" y=""507"" width=""56"" height=""56"" rx=""14"" ry=""14"" fill=""#ffffff"" stroke=""#ffffff"" stroke-width=""3"" />");
        sb.AppendLine($@"  <rect x=""277"" y=""512"" width=""46"" height=""46"" rx=""10"" ry=""10"" fill=""{primaryColor}"" />");
        // Notebook / menu booklet ("cuadernito")
        sb.AppendLine(@"  <rect x=""284"" y=""518"" width=""32"" height=""34"" rx=""4"" ry=""4"" fill=""#ffffff"" />");
        // Spine on the left
        sb.AppendLine(@"  <rect x=""284"" y=""518"" width=""6"" height=""34"" rx=""2"" ry=""2"" fill=""#e2ede8"" />");
        // Spiral binding rings
        sb.AppendLine($@"  <circle cx=""287"" cy=""524"" r=""1.2"" fill=""{primaryColor}"" />");
        sb.AppendLine($@"  <circle cx=""287"" cy=""529"" r=""1.2"" fill=""{primaryColor}"" />");
        sb.AppendLine($@"  <circle cx=""287"" cy=""534"" r=""1.2"" fill=""{primaryColor}"" />");
        sb.AppendLine($@"  <circle cx=""287"" cy=""539"" r=""1.2"" fill=""{primaryColor}"" />");
        // Brand initials CQ
        sb.AppendLine($@"  <text x=""302"" y=""534"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-weight=""900"" font-size=""12"" fill=""{primaryColor}"" letter-spacing=""-0.5"">CQ</text>");
        // Menu item lines
        sb.AppendLine($@"  <line x1=""294"" y1=""539"" x2=""310"" y2=""539"" stroke=""{primaryColor}"" stroke-width=""1.2"" stroke-linecap=""round"" opacity=""0.7"" />");
        sb.AppendLine($@"  <line x1=""296"" y1=""543"" x2=""308"" y2=""543"" stroke=""{primaryColor}"" stroke-width=""1.2"" stroke-linecap=""round"" opacity=""0.45"" />");

        // Text below QR
        sb.AppendLine(@"  <text x=""300"" y=""775"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-weight=""650"" font-size=""19"" fill=""#526662"">Escanea o entra a</text>");

        // URL Pill Badge
        sb.AppendLine($@"  <rect x=""{pillX}"" y=""802"" width=""{pillWidth}"" height=""54"" rx=""27"" ry=""27"" fill=""{primaryColor}"" />");
        sb.AppendLine($@"  <text x=""300"" y=""836"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-weight=""800"" font-size=""20"" fill=""#ffffff"">{safeDisplayUrl}</text>");

        // Footer
        sb.AppendLine($@"  <text x=""300"" y=""995"" text-anchor=""middle"" font-family=""'Segoe UI', Roboto, Helvetica, Arial, sans-serif"" font-size=""15"" fill=""#ffffff"" opacity=""0.88"">Hecho con <tspan font-weight=""800"">{watermark}</tspan></text>");
        sb.AppendLine(@"</svg>");

        return sb.ToString();
    }

    private static bool IsValidHexColor(string? color)
    {
        return !string.IsNullOrWhiteSpace(color) && Regex.IsMatch(color.Trim(), @"^#[0-9A-Fa-f]{6}$");
    }

    private static string GetInitials(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "QR";
        var words = text.Trim().Split([' ', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 1)
            return words[0].Length >= 2 ? words[0][..2].ToUpperInvariant() : words[0].ToUpperInvariant();
        return $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}";
    }

    private static bool IsValidHost(Uri uri)
    {
        if (uri.Scheme == Uri.UriSchemeHttps)
            return true;

        if (uri.IsLoopback)
            return true;

        if (IPAddress.TryParse(uri.Host, out var ip))
        {
            if (IPAddress.IsLoopback(ip))
                return true;

            var bytes = ip.GetAddressBytes();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                return bytes[0] == 10
                    || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    || (bytes[0] == 192 && bytes[1] == 168);
            }
        }

        return false;
    }
}
