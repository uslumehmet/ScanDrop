using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScanDrop.Core;

namespace ScanDrop;

/// <summary>Panodaki resmi (ör. ekran görüntüsü) telefona gönderilebilecek bir dosyaya çevirir.</summary>
internal static class ClipboardImage
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScanDrop", "Yapistirilan");

    public static bool Exists => Clipboard.ContainsImage() || Clipboard.ContainsData("PNG");

    public static string? SaveToFile()
    {
        Directory.CreateDirectory(Folder);
        var draft = Path.Combine(Folder, Guid.NewGuid().ToString("N"));
        if (Clipboard.GetData("PNG") is MemoryStream png)
        {
            File.WriteAllBytes(draft, png.ToArray());
        }
        else
        {
            if (Clipboard.GetImage() is not { } image) return null;
            var encoder = new PngBitmapEncoder();
            // Windows panodaki resmin saydamlığını bazen sıfır verir; saydamlık atılmazsa resim boş görünür.
            encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)));
            using var file = File.Create(draft);
            encoder.Save(file);
        }
        var name = Lang.T("Yapıştırılan resim", "Pasted image") + $" {DateTime.Now:yyyy-MM-dd HH.mm.ss}.png";
        return SafeName.MoveWithoutOverwriting(draft, Folder, name);
    }

    /// <summary>Bu dosyalar yalnızca program açıkken gerekir.</summary>
    public static void DeleteAll()
    {
        try { if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
