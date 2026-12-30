using ScanDrop.Core;

namespace ScanDrop.Tests;

public class SafeNameTests
{
    [Theory]
    [InlineData("IMG_2992.HEIC", "IMG_2992.HEIC")]
    [InlineData("Çağrı düğün ışığı.jpg", "Çağrı düğün ışığı.jpg")]
    [InlineData(@"..\..\Windows\System32\kotu.dll", "kotu.dll")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\Users\x\a.txt", "a.txt")]
    [InlineData("a:gizli.txt", "a_gizli.txt")]
    [InlineData("soru?.txt", "soru_.txt")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("com1.tar.gz", "_com1.tar.gz")]
    [InlineData("son nokta. . ", "son nokta")]
    [InlineData("foto\u202Egpj.exe", "fotogpj.exe")]
    [InlineData("satir\r\nsonu.txt", "satirsonu.txt")]
    [InlineData("..", "dosya")]
    [InlineData("", "dosya")]
    [InlineData(null, "dosya")]
    public void Ad_guvenli_hale_gelir(string? raw, string expected) => Assert.Equal(expected, SafeName.Clean(raw));

    [Fact]
    public void Uzun_ad_kisalir_uzanti_kalir()
    {
        var name = SafeName.Clean(new string('a', 500) + ".jpeg");
        Assert.Equal(150, name.Length);
        Assert.EndsWith(".jpeg", name);
    }
}
