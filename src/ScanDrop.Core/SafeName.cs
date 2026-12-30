using System.Globalization;
using System.Text;

namespace ScanDrop.Core;

/// <summary>Telefondan gelen dosya adını Windows'ta güvenle kullanılacak hâle getirir.</summary>
public static class SafeName
{
    private const int MaxLength = 150;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    public static string Clean(string? raw)
    {
        var name = raw ?? "";
        // Yol gelirse yalnızca son parça alınır: "..\..\Windows\x.dll" → "x.dll"
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];

        var text = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            // Biçim karakterleri (ör. sağdan sola yazdıran U+202E) uzantıyı olduğundan farklı gösterebilir.
            if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
            text.Append(c is '<' or '>' or ':' or '"' or '|' or '?' or '*' ? '_' : c);
        }

        name = text.ToString().Trim().TrimEnd('.', ' ');
        if (name.Length == 0) return "dosya";

        if (name.Length > MaxLength)
        {
            var extension = Path.GetExtension(name);
            if (extension.Length > 20) extension = "";
            var cut = MaxLength - extension.Length;
            if (char.IsHighSurrogate(name[cut - 1])) cut--;
            name = name[..cut].TrimEnd('.', ' ') + extension;
        }

        var stem = name.Split('.')[0].TrimEnd(' ');
        return Reserved.Contains(stem) ? "_" + name : name;
    }

    /// <summary>Tamamlanan dosyayı klasöre koyar. Aynı adda dosya varsa üstüne yazmaz, "ad (1).jpg" yapar.</summary>
    public static string MoveWithoutOverwriting(string source, string folder, string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        for (var i = 0; ; i++)
        {
            var target = Path.Combine(folder, i == 0 ? name : $"{stem} ({i}){extension}");
            if (File.Exists(target) || Directory.Exists(target)) continue;
            try
            {
                File.Move(source, target, overwrite: false);
                return target;
            }
            catch (IOException) when (File.Exists(target))
            {
                // Aynı anda biten başka bir dosya bu adı aldı, sıradaki sayıyı dene.
            }
        }
    }
}
