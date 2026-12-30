namespace ScanDrop.Core;

/// <summary>Uygulamanın adı. Ad değişince yalnızca burası ve csproj'daki AssemblyName değişir.</summary>
public static class AppInfo
{
    public const string Name = "ScanDrop";
    public const int PreferredPort = 45872;

    /// <summary>
    /// yardimci-sayfa klasörünün yayındaki adresi. iPhone fotoğrafları topluca galeriye ancak güvenli (https)
    /// bir sayfadan kaydediyor. Boşsa telefonda resimler tek tek kaydedilir.
    /// </summary>
    public static readonly string? HelperPage = "https://uslumehmet.github.io/ScanDrop/";
}
