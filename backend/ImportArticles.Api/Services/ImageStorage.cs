using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace ImportArticles.Api.Services;

public class ImageStorage(IWebHostEnvironment env)
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string RequestPath = "/uploads";

    public string RootPath => Path.Combine(env.ContentRootPath, "uploads");

    /// <summary>Saves a JPEG, PNG or WebP image after checking its file signature. Returns the public URL path.</summary>
    public async Task<string?> SaveAsync(IFormFile file, string folder, CancellationToken ct)
    {
        if (file.Length == 0 || file.Length > MaxBytes) return null;

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAsync(header.AsMemory(0, header.Length), ct);
        var extension = DetectExtension(header.AsSpan(0, read));
        if (extension is null) return null;

        var directory = Path.Combine(RootPath, folder);
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var output = File.Create(Path.Combine(directory, fileName));
        await output.WriteAsync(header.AsMemory(0, read), ct);
        await input.CopyToAsync(output, ct);
        return $"{RequestPath}/{folder}/{fileName}";
    }

    public void Delete(string url)
    {
        if (!url.StartsWith(RequestPath + "/", StringComparison.Ordinal)) return;
        var relative = url[(RequestPath.Length + 1)..].Replace('/', Path.DirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(RootPath, relative));
        if (!path.StartsWith(Path.GetFullPath(RootPath), StringComparison.OrdinalIgnoreCase)) return;
        if (File.Exists(path)) File.Delete(path);
    }

    private static string? DetectExtension(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
        if (h.Length >= 4 && h[0] == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G') return ".png";
        if (h.Length >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' &&
            h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P') return ".webp";
        return null;
    }
}
