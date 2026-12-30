namespace ScanDrop.Core;

/// <summary>Telefondan gelen dosyalar, kullanıcı "İndir" diyene kadar programın kendi bekleme klasöründe durur.</summary>
public sealed class ReceivedFiles(TransferHub hub, string waiting)
{
    private readonly Lock _moving = new();

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScanDrop", "Bekleyenler");

    /// <summary>Telefondan gelen her dosya önce buraya yazılır.</summary>
    public string Folder => waiting;

    /// <summary>Program kapanmadan indirilmemiş dosyaları yeniden listeler, yarım kalanları siler.</summary>
    public void Restore()
    {
        TransferServer.DeleteLeftovers(waiting);
        if (!Directory.Exists(waiting)) return;
        foreach (var file in new DirectoryInfo(waiting).GetFiles().OrderBy(f => f.LastWriteTimeUtc))
            hub.Complete(hub.BeginReceive(file.Name, file.Length).Id, file.FullName);
    }

    /// <summary>Dosyayı seçilen klasöre taşır ve yeni yerini verir. İkinci kez çağrılırsa yeni kopya oluşturmaz.</summary>
    public string Save(long id, string folder)
    {
        lock (_moving)
        {
            if (Find(id) is not { Path: { } path } file) throw new FileNotFoundException();
            if (file.Saved) return path;
            Directory.CreateDirectory(folder);
            var saved = SafeName.MoveWithoutOverwriting(path, folder, file.Name);
            hub.MarkSaved(id, saved);
            return saved;
        }
    }

    /// <summary>Satırı kaldırır. Yalnızca indirilmemiş, yani bekleme klasöründeki dosya silinir.</summary>
    public void Remove(long id)
    {
        lock (_moving)
        {
            if (Find(id) is { Saved: false, Path: { } path }) File.Delete(path);
            hub.Remove(id);
        }
    }

    private Transfer? Find(long id) =>
        hub.Snapshot().Transfers.FirstOrDefault(t => t.Id == id && t.Direction == TransferDirection.FromPhone);
}
