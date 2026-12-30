using Microsoft.AspNetCore.StaticFiles;

namespace ScanDrop.Core;

/// <summary>Uzantıya göre dosya türleri.</summary>
internal static class MediaTypes
{
    // Tarayıcıda açılması güvenli olan resimler. SVG ve HTML içinde kod çalışabildiği için burada yok.
    private static readonly Dictionary<string, string> Images = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif",
        [".webp"] = "image/webp", [".heic"] = "image/heic", [".heif"] = "image/heif",
    };

    private static readonly HashSet<string> Videos = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".m4v" };

    private static readonly FileExtensionContentTypeProvider Known = new();

    public static string Of(string path) =>
        Images.GetValueOrDefault(Path.GetExtension(path))
        ?? (Known.TryGetContentType(path, out var type) ? type : "application/octet-stream");

    public static bool CanPreview(string path) => Images.ContainsKey(Path.GetExtension(path));

    /// <summary>Telefonun galerisine kaydedilebilen fotoğraf ve videolar.</summary>
    public static bool GoesToGallery(string path) => CanPreview(path) || Videos.Contains(Path.GetExtension(path));
}
