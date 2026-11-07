using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace CatalogosQR.Infrastructure.Catalogs;

public interface IImageStorage
{
    Task<string> SaveAsync(Guid tenantId, byte[] bytes, string extension, CancellationToken ct);
    Task<Stream> OpenReadAsync(string key, CancellationToken ct);
}

public sealed class LocalImageStorage(IWebHostEnvironment environment, IConfiguration configuration) : IImageStorage
{
    private readonly string _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuration["FileStorage:ImagePath"] ?? "App_Data/images"));

    public async Task<string> SaveAsync(Guid tenantId, byte[] bytes, string extension, CancellationToken ct)
    {
        var tenantFolder = tenantId.ToString("N");
        var folder = Path.Combine(_root, tenantFolder);
        Directory.CreateDirectory(folder);
        var key = $"{tenantFolder}/{Guid.NewGuid():N}{extension}";
        var path = GetSafePath(key);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await stream.WriteAsync(bytes, ct);
        return key;
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Stream stream = new FileStream(GetSafePath(key), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    private string GetSafePath(string key)
    {
        if (!Regex.IsMatch(key, "^[a-f0-9]{32}/[a-f0-9]{32}\\.(jpg|png|webp)$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Clave de imagen no válida.");
        var path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ruta de imagen no válida.");
        return path;
    }
}
