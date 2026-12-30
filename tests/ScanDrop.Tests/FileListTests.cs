using ScanDrop.Core;

namespace ScanDrop.Tests;

public sealed class FileListTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("aktar-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Create(string relative, FileAttributes extra = 0)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
        if (extra != 0) File.SetAttributes(path, extra);
        return path;
    }

    [Fact]
    public void Klasorun_icindeki_dosyalar_tek_tek_gelir()
    {
        string[] expected = [Create(@"tatil\1.jpg"), Create(@"tatil\2.jpg"), Create(@"tatil\deniz\3.jpg")];
        var single = Create("not.txt");
        Assert.Equal([single, .. expected], FileList.Expand([single, Path.Combine(_root, "tatil")]));
    }

    [Fact]
    public void Gizli_dosyalar_gonderilmez()
    {
        var photo = Create(@"tatil\1.jpg");
        Create(@"tatil\Thumbs.db", FileAttributes.Hidden);
        Assert.Equal([photo], FileList.Expand([Path.Combine(_root, "tatil")]));
    }

    [Fact]
    public void Cok_dosyali_klasor_hic_eklenmez()
    {
        for (var i = 0; i < 4; i++) Create($@"cok\{i}.txt");
        Assert.Null(FileList.Expand([Path.Combine(_root, "cok")], limit: 3));
        Assert.Equal(4, FileList.Expand([Path.Combine(_root, "cok")], limit: 4)!.Count);
    }

    [Fact]
    public void Bos_klasorden_dosya_cikmaz() =>
        Assert.Empty(FileList.Expand([Directory.CreateDirectory(Path.Combine(_root, "bos")).FullName])!);
}
