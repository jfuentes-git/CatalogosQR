namespace CatalogosQR.Application.Catalogs;

public sealed record ImageUploadResult(Guid Id, string Url, string ContentType, long SizeBytes);

public interface ICatalogMediaService
{
    Task<ImageUploadResult> AddProductImageAsync(Guid productId, byte[] bytes, string contentType, string? altText, CancellationToken ct);
    Task SetPrimaryProductImageAsync(Guid productId, Guid imageId, CancellationToken ct);
    Task DeleteProductImageAsync(Guid productId, Guid imageId, CancellationToken ct);
    Task<(Stream Stream, string ContentType)> OpenImageAsync(Guid imageId, CancellationToken ct);
}

public interface IQrCodeService
{
    Task<string> GetCatalogQrSvgAsync(string slug, string? baseUrl = null, CancellationToken ct = default);
}
