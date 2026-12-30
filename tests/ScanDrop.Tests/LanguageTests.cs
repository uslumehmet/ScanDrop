using System.Globalization;
using System.Net;
using ScanDrop.Core;

namespace ScanDrop.Tests;

public class LanguageTests
{
    [Theory]
    [InlineData(AppLanguage.Turkish, "Dosya seç", "1,5 KB")]
    [InlineData(AppLanguage.English, "Choose files", "1.5 KB")]
    public void Yazi_ve_sayi_secilen_dilde(AppLanguage language, string text, string size)
    {
        using var _ = Lang.Use(language);
        Assert.Equal(text, Lang.T("Dosya seç", "Choose files"));
        Assert.Equal(size, SizeText.Format(1536));
    }

    [Theory]
    [InlineData("tr-TR", AppLanguage.Turkish)]
    [InlineData("en-GB", AppLanguage.English)]
    [InlineData("de-DE", AppLanguage.English)]
    public void Ilk_dil_windowstan_gelir(string culture, AppLanguage expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try { Assert.Equal(expected, Lang.Detect()); }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Ag_adi_dil_degisince_degisir()
    {
        var network = new LanAddress(IPAddress.Parse("192.168.1.5"), NetworkKind.Cable);
        using (Lang.Use(AppLanguage.Turkish)) Assert.Equal("Kablolu ağ (192.168.1.5)", network.ToString());
        using (Lang.Use(AppLanguage.English)) Assert.Equal("Wired network (192.168.1.5)", network.ToString());
    }

    [Fact]
    public void Secilen_dil_hatirlanir()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("aktar-test-").FullName, "ayarlar.json");
        new AppSettings { Language = AppLanguage.English, Folder = @"D:\x" }.Save(path);
        Assert.Equal(AppLanguage.English, AppSettings.Load(path).Language);
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
    }
}
