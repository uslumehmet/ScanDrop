using ScanDrop.Core;

namespace ScanDrop.Tests;

public sealed class ReceivedFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("aktar-test-").FullName;
    private readonly TransferHub _hub = new();
    private readonly ReceivedFiles _files;

    private string Waiting => Path.Combine(_root, "bekleyen");
    private string Target => Path.Combine(_root, "indirilenler");

    public ReceivedFilesTests()
    {
        _files = new ReceivedFiles(_hub, Waiting);
        Directory.CreateDirectory(Waiting);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private long Receive(string name, string content)
    {
        var path = Path.Combine(Waiting, name);
        File.WriteAllText(path, content);
        var id = _hub.BeginReceive(name, content.Length).Id;
        _hub.Complete(id, path);
        return id;
    }

    private Transfer Row(long id) => _hub.Snapshot().Transfers.Single(t => t.Id == id);

    [Fact]
    public void Indirince_secilen_klasore_tasinir()
    {
        var id = Receive("foto.jpg", "içerik");
        Assert.False(Row(id).Saved);

        var saved = _files.Save(id, Target);

        Assert.Equal(Path.Combine(Target, "foto.jpg"), saved);
        Assert.Equal("içerik", File.ReadAllText(saved));
        Assert.Empty(Directory.GetFiles(Waiting));
        Assert.True(Row(id).Saved);
        Assert.Equal(saved, Row(id).Path);
    }

    [Fact]
    public void Indirilen_klasordeki_ayni_adli_dosyanin_ustune_yazmaz()
    {
        Directory.CreateDirectory(Target);
        File.WriteAllText(Path.Combine(Target, "foto.jpg"), "eski");
        var saved = _files.Save(Receive("foto.jpg", "yeni"), Target);
        Assert.Equal("foto (1).jpg", Path.GetFileName(saved));
        Assert.Equal("eski", File.ReadAllText(Path.Combine(Target, "foto.jpg")));
    }

    [Fact]
    public void Iki_kez_basilinca_ikinci_kopya_olusmaz()
    {
        var id = Receive("foto.jpg", "x");
        Assert.Equal(_files.Save(id, Target), _files.Save(id, Target));
        Assert.Single(Directory.GetFiles(Target));
    }

    [Fact]
    public void Indirilmeyen_dosya_program_yeniden_acilinca_listede_durur()
    {
        File.WriteAllText(Path.Combine(Waiting, "video.mp4"), "12345");
        File.WriteAllText(Path.Combine(Waiting, Guid.NewGuid().ToString("N") + ".aktariliyor"), "yarım");

        _files.Restore();

        var row = Assert.Single(_hub.Snapshot().Transfers);
        Assert.Equal(("video.mp4", 5, TransferState.Done, TransferDirection.FromPhone, false), (row.Name, row.Size, row.State, row.Direction, row.Saved));
        Assert.Empty(Directory.GetFiles(Waiting, "*.aktariliyor"));
        Assert.True(File.Exists(_files.Save(row.Id, Target)));
    }

    [Fact]
    public void Bekleme_klasoru_yoksa_acilis_bozulmaz()
    {
        Directory.Delete(Waiting);
        _files.Restore();
        Assert.Empty(_hub.Snapshot().Transfers);
    }

    [Fact]
    public void Indirilmeden_silinen_dosya_diskte_kalmaz()
    {
        _files.Remove(Receive("foto.jpg", "x"));
        Assert.Empty(_hub.Snapshot().Transfers);
        Assert.Empty(Directory.GetFiles(Waiting));
    }

    [Fact]
    public void Indirilmis_dosya_listeden_kalkinca_silinmez()
    {
        var id = Receive("foto.jpg", "x");
        var saved = _files.Save(id, Target);
        _files.Remove(id);
        Assert.Empty(_hub.Snapshot().Transfers);
        Assert.True(File.Exists(saved));
    }

    [Fact]
    public void Telefona_gonderilen_dosya_listeden_kalkinca_silinmez()
    {
        var path = Path.Combine(_root, "odev.pdf");
        File.WriteAllText(path, "x");
        _files.Remove(_hub.ShareFile(path).Id);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Liste_temizlenince_hicbir_dosya_silinmez()
    {
        var shared = Path.Combine(_root, "odev.pdf");
        File.WriteAllText(shared, "x");
        _hub.ShareFile(shared);
        _hub.Complete(_hub.ShareFile(shared).Id); // Telefonun indirdiği
        var saved = _files.Save(Receive("foto.jpg", "x"), Target);
        _hub.ShareText("merhaba");
        _hub.ReceiveText("selam");
        _hub.Fail(_hub.BeginReceive("yarim.mp4", 5).Id, TransferError.Interrupted);

        _hub.Clear();

        Assert.Empty(_hub.Snapshot().Transfers);
        Assert.True(File.Exists(shared));
        Assert.True(File.Exists(saved));
    }

    [Fact]
    public void Liste_temizlenince_indirilmemis_dosya_ve_suren_aktarim_kalir()
    {
        var unsaved = Receive("foto.jpg", "x");
        var running = _hub.BeginReceive("video.mp4", 100).Id;

        _hub.Clear();

        Assert.Equal([unsaved, running], _hub.Snapshot().Transfers.Select(t => t.Id));
        Assert.True(File.Exists(_files.Save(unsaved, Target)));
    }
}
