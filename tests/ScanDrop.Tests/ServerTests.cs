using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using ScanDrop.Core;

namespace ScanDrop.Tests;

public sealed class ServerTests : IAsyncLifetime
{
    private readonly string _root = Directory.CreateTempSubdirectory("aktar-test-").FullName;
    private readonly TransferHub _hub = new();
    private readonly TransferServer _server;
    private HttpClient _phone = null!;

    private string Inbox => Path.Combine(_root, "gelen");

    public ServerTests() => _server = new TransferServer(_hub, () => Inbox, "https://ornek.example/kaydet.html");

    public async Task InitializeAsync()
    {
        await _server.StartAsync(IPAddress.Loopback, 0);
        _phone = Client();
        _phone.DefaultRequestHeaders.Add("X-Aktar", "1");
        _phone.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)");
        (await _phone.GetAsync("/b/" + _hub.Token)).EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync()
    {
        _phone.Dispose();
        await _server.DisposeAsync();
        Directory.Delete(_root, recursive: true);
    }

    private HttpClient Client() => new(new HttpClientHandler { CookieContainer = new CookieContainer() })
    {
        BaseAddress = new Uri($"http://127.0.0.1:{_server.Port}"),
    };

    private static ByteArrayContent Bytes(int length, int seed = 1)
    {
        var data = new byte[length];
        new Random(seed).NextBytes(data);
        return new ByteArrayContent(data);
    }

    [Fact]
    public async Task Dosya_bayt_bayt_ayni_gelir()
    {
        var content = Bytes(5_000_000);
        var response = await _phone.PostAsync("/api/yukle?ad=" + Uri.EscapeDataString("düğün fotoğrafı.jpg"), content);
        response.EnsureSuccessStatusCode();

        Assert.Equal(await content.ReadAsByteArrayAsync(), await File.ReadAllBytesAsync(Path.Combine(Inbox, "düğün fotoğrafı.jpg")));
        var row = Assert.Single(_hub.Snapshot().Transfers);
        Assert.Equal(TransferState.Done, row.State);
        Assert.Single(Directory.GetFiles(Inbox)); // geçici dosya kalmadı
    }

    [Fact]
    public async Task Bos_dosya_da_gelir()
    {
        (await _phone.PostAsync("/api/yukle?ad=bos.txt", Bytes(0))).EnsureSuccessStatusCode();
        Assert.Equal(0, new FileInfo(Path.Combine(Inbox, "bos.txt")).Length);
    }

    [Fact]
    public async Task Ayni_adli_dosyanin_ustune_yazilmaz()
    {
        await Task.WhenAll(Enumerable.Range(1, 8).Select(i => _phone.PostAsync("/api/yukle?ad=image.jpg", Bytes(100_000, i))));
        var files = Directory.GetFiles(Inbox);
        Assert.Equal(8, files.Length);
        Assert.Equal(8, files.Select(f => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))).Distinct().Count());
    }

    [Fact]
    public async Task Klasor_disina_yazilamaz()
    {
        (await _phone.PostAsync("/api/yukle?ad=" + Uri.EscapeDataString(@"..\..\disari.txt"), Bytes(10))).EnsureSuccessStatusCode();
        Assert.True(File.Exists(Path.Combine(Inbox, "disari.txt")));
    }

    [Fact]
    public async Task Yarim_kalan_dosya_silinir()
    {
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync(IPAddress.Loopback, _server.Port);
            var head = $"POST /api/yukle?ad=yarim.mp4 HTTP/1.1\r\nHost: 127.0.0.1:{_server.Port}\r\nCookie: aktar={_hub.Token}\r\nX-Aktar: 1\r\nContent-Length: 1000000\r\n\r\n";
            await tcp.GetStream().WriteAsync(Encoding.ASCII.GetBytes(head + new string('x', 5000)));
            await Until(() => _hub.Snapshot().Transfers.Any(t => t.Transferred >= 5000));
        }
        await Until(() => _hub.Snapshot().Transfers[0].State == TransferState.Failed);
        await Until(() => Directory.GetFiles(Inbox).Length == 0);
    }

    [Fact]
    public async Task Bilgisayardan_dosya_iner_ve_aldi_sayilir()
    {
        var path = Path.Combine(_root, "ödev raporu.pdf");
        await File.WriteAllBytesAsync(path, await Bytes(300_000).ReadAsByteArrayAsync());
        var shared = _hub.ShareFile(path);

        var response = await _phone.GetAsync("/dosya/" + shared.Id);
        Assert.Equal(await File.ReadAllBytesAsync(path), await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("ödev raporu.pdf", response.Content.Headers.ContentDisposition.FileNameStar);
        await Until(() => _hub.Snapshot().Transfers[0].State == TransferState.Done);
    }

    /// <summary>Safari, türünü tanıdığı PDF'i indirmek yerine açıyor.</summary>
    [Theory]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)", "application/octet-stream")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)", "application/octet-stream")] // iPad kendini böyle tanıtıyor
    [InlineData("Mozilla/5.0 (Linux; Android 15; Mobile)", "application/pdf")]
    public async Task Pdf_iphoneda_acilmaz_iner(string userAgent, string expected)
    {
        var path = Path.Combine(_root, "a.pdf");
        await File.WriteAllTextAsync(path, "%PDF-1.7");
        _phone.DefaultRequestHeaders.UserAgent.Clear();
        _phone.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        var response = await _phone.GetAsync("/dosya/" + _hub.ShareFile(path).Id);
        Assert.Equal(expected, response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("a.pdf", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
    }

    [Fact]
    public async Task Resim_iphoneda_sayfada_gorunebilir()
    {
        var path = Path.Combine(_root, "a.heic");
        await File.WriteAllTextAsync(path, "x");
        var response = await _phone.GetAsync($"/dosya/{_hub.ShareFile(path).Id}?goster=1");
        Assert.Equal("image/heic", response.Content.Headers.ContentType!.MediaType);
    }

    [Theory]
    [InlineData("a.jpg", "image/jpeg", true)]
    [InlineData("a.HEIC", "image/heic", true)]
    [InlineData("a.mov", "video/quicktime", true)]
    [InlineData("a.mp4", "video/mp4", true)]
    [InlineData("a.svg", "image/svg+xml", false)]
    [InlineData("a.pdf", "application/pdf", false)]
    [InlineData("a.bilinmeyen", "application/octet-stream", false)]
    public async Task Telefon_neyin_galeriye_gidecegini_bilir(string name, string type, bool gallery)
    {
        var path = Path.Combine(_root, name);
        await File.WriteAllTextAsync(path, "x");
        _hub.ShareFile(path);
        var json = JsonDocument.Parse(await _phone.GetStringAsync("/api/durum")).RootElement;
        var item = json.GetProperty("gelenler")[0];
        Assert.Equal(type, item.GetProperty("tur").GetString());
        Assert.Equal(gallery, item.GetProperty("galeri").GetBoolean());
        Assert.Equal("https://ornek.example/kaydet.html", json.GetProperty("yardimci").GetString());
    }

    /// <summary>Telefon kendi dilinde yazsın diye hata cümle değil kod olarak gider.</summary>
    [Fact]
    public async Task Hata_kod_olarak_gider()
    {
        var response = await _phone.PostAsync("/api/metin", new StringContent("  "));
        Assert.Equal("metin-bos", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("hata").GetString());
    }

    [Theory]
    [InlineData("tr-TR,tr;q=0.9", "paylaşılmıyor")]
    [InlineData("en-US,en;q=0.9", "no longer shared")]
    public async Task Olmayan_dosyanin_yazisi_telefonun_dilinde(string language, string expected)
    {
        _phone.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        Assert.Contains(expected, await (await _phone.GetAsync("/dosya/999")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Dil_dosyasi_karekodsuz_da_gelir()
    {
        using var stranger = Client();
        Assert.Equal(HttpStatusCode.OK, (await stranger.GetAsync("/dil.js")).StatusCode);
    }

    [Fact]
    public async Task Html_ve_svg_sayfada_acilmaz_hep_indirilir()
    {
        foreach (var name in new[] { "a.html", "a.svg" })
        {
            var path = Path.Combine(_root, name);
            await File.WriteAllTextAsync(path, "<script>1</script>");
            var response = await _phone.GetAsync($"/dosya/{_hub.ShareFile(path).Id}?goster=1");
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        }
    }

    [Fact]
    public async Task Listeden_kaldirilan_ve_gelen_dosya_indirilemez()
    {
        var path = Path.Combine(_root, "a.txt");
        await File.WriteAllTextAsync(path, "a");
        var shared = _hub.ShareFile(path);
        _hub.Remove(shared.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await _phone.GetAsync("/dosya/" + shared.Id)).StatusCode);

        await _phone.PostAsync("/api/yukle?ad=b.txt", Bytes(5));
        var received = _hub.Snapshot().Transfers.Single();
        Assert.Equal(HttpStatusCode.NotFound, (await _phone.GetAsync("/dosya/" + received.Id)).StatusCode);
    }

    [Fact]
    public async Task Telefon_listesini_temizler_dosyalar_silinmez()
    {
        var path = Path.Combine(_root, "a.txt");
        await File.WriteAllTextAsync(path, "a");
        await _phone.PostAsync("/api/yukle?ad=b.txt", Bytes(5));
        _hub.ShareFile(path);
        var last = _hub.ShareText("merhaba");
        var unseen = _hub.ShareFile(path); // Telefon bunu daha görmeden temizle dedi

        (await _phone.PostAsync($"/api/temizle?son={last.Id}", null)).EnsureSuccessStatusCode();

        Assert.Equal([TransferDirection.FromPhone, TransferDirection.ToPhone], _hub.Snapshot().Transfers.Select(t => t.Direction));
        Assert.Equal(unseen.Id, _hub.Snapshot().Transfers[1].Id);
        Assert.True(File.Exists(path));
        Assert.True(File.Exists(Path.Combine(Inbox, "b.txt")));
    }

    [Theory]
    [InlineData("/api/temizle")]
    [InlineData("/api/temizle?son=abc")]
    public async Task Bozuk_temizleme_istegi_listeye_dokunmaz(string path)
    {
        _hub.ShareText("merhaba");
        Assert.Equal(HttpStatusCode.BadRequest, (await _phone.PostAsync(path, null)).StatusCode);
        Assert.Single(_hub.Snapshot().Transfers);
    }

    [Fact]
    public async Task Kodu_bilmeyen_listeyi_temizleyemez()
    {
        var shared = _hub.ShareText("merhaba");
        using var stranger = Client();
        stranger.DefaultRequestHeaders.Add("X-Aktar", "1");
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsync($"/api/temizle?son={shared.Id}", null)).StatusCode);
        Assert.Single(_hub.Snapshot().Transfers);
    }

    [Fact]
    public async Task Metin_iki_yonde_gider()
    {
        (await _phone.PostAsync("/api/metin", new StringContent(" şifre: çğıöşü \n"))).EnsureSuccessStatusCode();
        Assert.Equal("şifre: çğıöşü", _hub.Snapshot().Transfers.Single().Text);

        _hub.ShareText("https://voilacv.com");
        var json = JsonDocument.Parse(await _phone.GetStringAsync("/api/durum")).RootElement;
        var item = Assert.Single(json.GetProperty("gelenler").EnumerateArray().ToList());
        Assert.Equal("https://voilacv.com", item.GetProperty("metin").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await _phone.PostAsync("/api/metin", new StringContent("  "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _phone.PostAsync("/api/metin", new StringContent(new string('a', 100_001)))).StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/api/durum")]
    [InlineData("/dosya/1")]
    public async Task Kodu_bilmeyen_giremez(string path)
    {
        using var stranger = Client();
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync("/b/yanlis-kod")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Baska_site_adina_gonderilemez()
    {
        using var noHeader = new HttpRequestMessage(HttpMethod.Post, "/api/metin") { Content = new StringContent("a") };
        using var plain = Client();
        await plain.GetAsync("/b/" + _hub.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.SendAsync(noHeader)).StatusCode);

        using var foreign = new HttpRequestMessage(HttpMethod.Post, "/api/metin") { Content = new StringContent("a") };
        foreign.Headers.Add("Origin", "http://kotu.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await _phone.SendAsync(foreign)).StatusCode);

        using var rebinding = new HttpRequestMessage(HttpMethod.Get, "/api/durum");
        rebinding.Headers.Host = "kotu.example";
        Assert.Equal(HttpStatusCode.BadRequest, (await _phone.SendAsync(rebinding)).StatusCode);
    }

    [Fact]
    public async Task Karekod_yenilenince_eski_telefon_cikar()
    {
        Assert.Equal("iPhone", _hub.Snapshot().Device);
        var old = _hub.Token;
        _hub.RenewToken();
        Assert.Null(_hub.Snapshot().Device);
        Assert.Equal(HttpStatusCode.Forbidden, (await _phone.GetAsync("/api/durum")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _phone.GetAsync("/b/" + old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _phone.GetAsync("/b/" + _hub.Token)).StatusCode);
    }

    [Fact]
    public void Yalnizca_kendi_yarim_dosyalari_temizlenir()
    {
        var own = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".aktariliyor");
        var users = Path.Combine(_root, "tatil.aktariliyor");
        File.WriteAllText(own, "x");
        File.WriteAllText(users, "x");
        TransferServer.DeleteLeftovers(_root);
        Assert.False(File.Exists(own));
        Assert.True(File.Exists(users));
    }

    [Theory]
    [InlineData("bytes=0-1", TransferState.Waiting)]
    [InlineData("bytes=50-", TransferState.Done)]
    public async Task Parca_parca_indirmede_son_parca_gidince_biter(string range, TransferState expected)
    {
        var path = Path.Combine(_root, "v.mp4");
        await File.WriteAllBytesAsync(path, new byte[100]);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/dosya/" + _hub.ShareFile(path).Id);
        request.Headers.TryAddWithoutValidation("Range", range);
        Assert.Equal(HttpStatusCode.PartialContent, (await _phone.SendAsync(request)).StatusCode);
        await Task.Delay(200);
        Assert.Equal(expected, _hub.Snapshot().Transfers[0].State);
    }

    [Fact]
    public async Task Kapi_doluysa_baska_kapi_bulunur()
    {
        await using var second = new TransferServer(new TransferHub(), () => Inbox);
        await second.StartAsync(IPAddress.Loopback, _server.Port);
        Assert.NotEqual(_server.Port, second.Port);
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (condition()) return;
            await Task.Delay(50);
        }
        Assert.Fail("Beklenen durum 5 saniyede oluşmadı.");
    }
}
