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

public sealed class QrCodeService(CatalogosQrDbContext db, IConfiguration configuration) : IQrCodeService
{
    public async Task<string> GetCatalogQrSvgAsync(string slug, CancellationToken ct)
    {
        var publicBaseUrl = configuration["PublicCatalogBaseUrl"]?.TrimEnd('/')
            ?? throw new InvalidOperationException("Falta configurar PublicCatalogBaseUrl.");
        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps && !baseUri.IsLoopback)
            throw new InvalidOperationException("PublicCatalogBaseUrl debe ser HTTPS.");
        var catalog = await db.Catalogs.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug && x.Status == CatalogStatus.Published, ct)
            ?? throw new KeyNotFoundException("Catálogo público no encontrado.");
        var qr = await db.QrConfigurations.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.CatalogId == catalog.Id && x.TenantId == catalog.TenantId && x.IsActive, ct);
        var url = $"{publicBaseUrl}/{Uri.EscapeDataString(slug)}";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(data).GetGraphic(8, "#111111", "#ffffff", true);
        if (qr?.WatermarkEnabled != true) return svg;
        var match = Regex.Match(svg, "width=\"(\\d+)\" height=\"(\\d+)\"", RegexOptions.CultureInvariant);
        if (!match.Success) return svg;
        var width = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var height = int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        var text = SecurityElement.Escape(qr.WatermarkText) ?? "CatálogosQR";
        svg = svg.Replace(match.Value, $"width=\"{width}\" height=\"{height + 30}\"").Replace("</svg>", $"<text x=\"{width / 2}\" y=\"{height + 22}\" text-anchor=\"middle\" font-family=\"Arial,sans-serif\" font-size=\"14\" fill=\"#444\">{text}</text></svg>");
        return svg;
    }
}
