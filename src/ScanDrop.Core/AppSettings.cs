using System.Text.Json;

namespace ScanDrop.Core;

public sealed class AppSettings
{
    public string? Folder { get; set; }

    /// <summary>Boşsa Windows'un diline göre seçilir.</summary>
    public AppLanguage? Language { get; set; }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScanDrop", "ayarlar.json");

    /// <summary>Dosya yoksa ya da bozuksa varsayılan ayarlarla açılır.</summary>
    public static AppSettings Load(string path)
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new AppSettings(); }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this));
    }
}
