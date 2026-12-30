using System.Security.Cryptography;
using System.Text;

namespace ScanDrop.Core;

public enum TransferDirection { FromPhone, ToPhone }
public enum TransferState { Waiting, Running, Done, Failed }
public enum TransferError { None, NoSpace, Interrupted, NotSaved }

/// <summary>Listede bir satır: gelen ya da giden bir dosya ya da metin.</summary>
public sealed record Transfer(
    long Id, TransferDirection Direction, string Name, long Size, long Transferred,
    TransferState State, string? Path, string? Text, TransferError Error = TransferError.None)
{
    /// <summary>Telefondan gelen dosya, kullanıcının seçtiği klasöre indirildi mi?</summary>
    public bool Saved { get; init; }

    /// <summary>Telefondan gelmiş, ama henüz seçilen klasöre indirilmemiş dosya.</summary>
    public bool IsUnsaved => this is { Direction: TransferDirection.FromPhone, Path: not null, Saved: false };

    /// <summary>Listeden kalkınca hiçbir dosya kaybolmaz.</summary>
    public bool CanClear => State != TransferState.Running && !IsUnsaved;
}

public sealed record HubSnapshot(IReadOnlyList<Transfer> Transfers, string? Device, bool DeviceOnline);

/// <summary>Pencere ile telefon sayfasının ortak durumu. Her iki taraf farklı iş parçacığından erişir.</summary>
public sealed class TransferHub
{
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(10);

    private readonly Lock _gate = new();
    private readonly List<Transfer> _transfers = [];
    private readonly TimeProvider _time;
    private long _nextId;
    private string? _device;
    private DateTimeOffset _deviceSeen;
    private string _token = NewToken();
    private CancellationTokenSource _session = new();

    public TransferHub(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    public string Token { get { lock (_gate) return _token; } }

    /// <summary>Karekod yenilenince iptal olur; süren aktarımlar da durur.</summary>
    public CancellationToken Session { get { lock (_gate) return _session.Token; } }

    public bool IsValid(string? candidate) =>
        candidate is not null &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), Encoding.UTF8.GetBytes(Token));

    /// <summary>Eski karekodu geçersiz yapar, bağlı telefonların erişimini keser.</summary>
    public void RenewToken()
    {
        CancellationTokenSource old;
        lock (_gate)
        {
            _token = NewToken();
            _device = null;
            old = _session;
            _session = new CancellationTokenSource();
        }
        old.Cancel();
    }

    public void DeviceSeen(string name)
    {
        lock (_gate)
        {
            _device = name;
            _deviceSeen = _time.GetUtcNow();
        }
    }

    public Transfer ShareFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("Dosya bulunamadı.", path);
        return Add(TransferDirection.ToPhone, info.Name, info.Length, TransferState.Waiting, info.FullName, null);
    }

    public Transfer ShareText(string text) =>
        Add(TransferDirection.ToPhone, "Metin", 0, TransferState.Waiting, null, text);

    public Transfer ReceiveText(string text) =>
        Add(TransferDirection.FromPhone, "Metin", 0, TransferState.Done, null, text);

    public Transfer BeginReceive(string name, long size) =>
        Add(TransferDirection.FromPhone, name, size, TransferState.Running, null, null);

    public void Progress(long id, long transferred) => Change(id, t => t with { Transferred = transferred });

    public void Complete(long id, string? path = null) => Change(id, t => t with
    {
        State = TransferState.Done,
        Transferred = t.Size,
        Path = path ?? t.Path,
        Name = path is null ? t.Name : System.IO.Path.GetFileName(path),
        Error = TransferError.None,
    });

    public void Fail(long id, TransferError error) => Change(id, t => t with { State = TransferState.Failed, Error = error });

    public void MarkSaved(long id, string path) => Change(id, t => t with
    {
        Path = path,
        Name = System.IO.Path.GetFileName(path),
        Saved = true,
    });

    /// <summary>Satırı listeden kaldırır, dosyaya dokunmaz. Giden dosyaysa telefon artık onu göremez.</summary>
    public void Remove(long id)
    {
        lock (_gate) _transfers.RemoveAll(t => t.Id == id && t.State != TransferState.Running);
    }

    /// <summary>Listeyi boşaltır, hiçbir dosyayı silmez. Süren aktarımlar ve indirilmemiş dosyalar listede kalır.</summary>
    public void Clear()
    {
        lock (_gate) _transfers.RemoveAll(t => t.CanClear);
    }

    /// <summary>Telefondaki listeyi boşaltır. Telefonun henüz görmediği, sonradan eklenen satırlar kalır.</summary>
    public void ClearShared(long lastSeenId)
    {
        lock (_gate) _transfers.RemoveAll(t => t.Direction == TransferDirection.ToPhone && t.Id <= lastSeenId);
    }

    public Transfer? FindShared(long id)
    {
        lock (_gate) return _transfers.Find(t => t.Id == id && t.Direction == TransferDirection.ToPhone);
    }

    public HubSnapshot Snapshot()
    {
        lock (_gate)
        {
            var online = _device is not null &&
                (_time.GetUtcNow() - _deviceSeen < OnlineWindow || _transfers.Exists(t => t.State == TransferState.Running));
            return new HubSnapshot([.. _transfers], _device, online);
        }
    }

    private Transfer Add(TransferDirection direction, string name, long size, TransferState state, string? path, string? text)
    {
        lock (_gate)
        {
            var transfer = new Transfer(++_nextId, direction, name, size, 0, state, path, text);
            _transfers.Add(transfer);
            return transfer;
        }
    }

    private void Change(long id, Func<Transfer, Transfer> change)
    {
        lock (_gate)
        {
            var index = _transfers.FindIndex(t => t.Id == id);
            if (index >= 0) _transfers[index] = change(_transfers[index]);
        }
    }

    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
