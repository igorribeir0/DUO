using SkiaSharp;

namespace Duo.Api.Services;

// Private files outside wwwroot. A single service replica owns the configured volume.
// In Development the default folder is outside the repository; production must opt in.
public sealed class PrivatePhotos(IConfiguration config, IWebHostEnvironment env)
{
    public const int MaxBytes = 512 * 1024;
    private readonly SemaphoreSlim writes = new(1, 1);
    private readonly string? root = ResolveRoot(config, env);
    public bool Enabled => root != null;

    private static string? ResolveRoot(IConfiguration config, IWebHostEnvironment env)
    {
        var configured = config["Duo:PhotoDirectory"];
        if (string.IsNullOrWhiteSpace(configured))
        {
            if (!env.IsDevelopment()) return null;
            configured = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DUO", "private-photos");
        }
        var path = Path.GetFullPath(configured);
        var web = Path.GetFullPath(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (path.Equals(web, comparison) || path.StartsWith(web + Path.DirectorySeparatorChar, comparison))
            throw new InvalidOperationException("Photo directory must be outside wwwroot.");
        return path;
    }

    private string PathFor(bool couple, Guid id) => Path.Combine(root!, couple ? "couples" : "profiles", id.ToString("N") + ".jpg");

    public async Task<byte[]?> ReadAsync(bool couple, Guid id, CancellationToken ct = default)
    {
        if (!Enabled) return null;
        try { return await File.ReadAllBytesAsync(PathFor(couple, id), ct); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public async Task<bool> SaveAsync(bool couple, Guid id, Stream stream, CancellationToken ct)
    {
        if (!Enabled) return false;
        // The controller already limits the request; cap the stream independently.
        using var input = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(), ct)) > 0)
        {
            if (input.Length + read > MaxBytes) return false;
            input.Write(buffer, 0, read);
        }
        if (input.Length < 4) return false;
        await writes.WaitAsync(ct);
        string? temporary = null;
        try
        {
            using var source = SKData.CreateCopy(input.ToArray());
            using var codec = SKCodec.Create(source);
            if (codec == null || codec.EncodedFormat != SKEncodedImageFormat.Jpeg ||
                codec.Info.Width < 1 || codec.Info.Height < 1 || codec.Info.Width > 1200 || codec.Info.Height > 1200)
                return false;
            var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using var bitmap = new SKBitmap(info);
            if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success) return false;
            using var image = SKImage.FromBitmap(bitmap);
            using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 80);
            if (encoded == null || encoded.Size > MaxBytes) return false;
            var path = PathFor(couple, id);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temporary, encoded.ToArray(), ct);
            File.Move(temporary, path, overwrite: true);
            temporary = null;
            return true;
        }
        finally
        {
            if (temporary != null) File.Delete(temporary);
            writes.Release();
        }
    }

    public async Task RemoveAsync(bool couple, Guid id, CancellationToken ct = default)
    {
        if (!Enabled) return;
        await writes.WaitAsync(ct);
        try { File.Delete(PathFor(couple, id)); }
        catch (DirectoryNotFoundException) { }
        finally { writes.Release(); }
    }
}
