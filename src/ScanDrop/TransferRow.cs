using System.ComponentModel;
using System.Windows;
using ScanDrop.Core;

namespace ScanDrop;

/// <summary>Listedeki bir satırın ekranda görünen hâli.</summary>
public sealed class TransferRow(Transfer transfer) : INotifyPropertyChanged
{
    private Transfer _transfer = transfer;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Transfer Transfer
    {
        get => _transfer;
        set
        {
            if (_transfer == value) return;
            _transfer = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // Bütün alanlar
        }
    }

    public void LanguageChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    public long Id => _transfer.Id;
    public string Title => _transfer.Text ?? _transfer.Name;
    public double Progress => _transfer.Size > 0 ? (double)_transfer.Transferred / _transfer.Size : 0;
    public bool IsFailed => _transfer.State == TransferState.Failed;

    public string Detail
    {
        get
        {
            var size = _transfer.Text is null ? ", " + SizeText.Format(_transfer.Size) : "";
            return (_transfer.Direction, _transfer.State) switch
            {
                (TransferDirection.FromPhone, TransferState.Running) => Lang.T("Telefondan geliyor", "Coming from the phone") +
                    $", {SizeText.Format(_transfer.Transferred)} / {SizeText.Format(_transfer.Size)}",
                (TransferDirection.FromPhone, TransferState.Failed) => ErrorText + Lang.T(", telefondan yeniden gönder", ", send it again from the phone"),
                (TransferDirection.FromPhone, _) when _transfer.Saved => Lang.T("İndirildi", "Downloaded") + size,
                (TransferDirection.FromPhone, _) => Lang.T("Telefondan geldi", "From the phone") + size,
                (_, TransferState.Done) => Lang.T("Telefon indirdi", "Downloaded by the phone") + size,
                _ when _transfer.Text is not null => Lang.T("Telefondaki sayfada görünüyor", "Shown on the phone page"),
                _ => Lang.T("Telefondaki sayfada indirilmeyi bekliyor", "Waiting on the phone page") + size,
            };
        }
    }

    private string ErrorText => _transfer.Error switch
    {
        TransferError.NoSpace => Lang.T("Diskte yer yok", "Not enough disk space"),
        TransferError.NotSaved => Lang.T("Kaydedilemedi", "Could not be saved"),
        _ => Lang.T("Yarıda kaldı", "Interrupted"),
    };

    /// <summary>Telefondan gelmiş, ama henüz seçilen klasöre indirilmemiş dosya.</summary>
    public bool IsUnsaved => _transfer.IsUnsaved;

    public string RemoveText => IsUnsaved ? Lang.T("Sil", "Delete") : Lang.T("Kaldır", "Remove");
    public string RemoveHint => IsUnsaved
        ? Lang.T("Dosyayı indirmeden siler. Telefondaki aslı durur.", "Deletes the file without downloading it. The original stays on the phone.")
        : Lang.T("Yalnızca listeden kaldırır, dosyayı silmez.", "Only removes it from the list, the file is not deleted.");

    public Visibility SaveVisibility => Show(IsUnsaved);
    public Visibility ProgressVisibility => Show(_transfer.State == TransferState.Running);
    public Visibility RevealVisibility => Show(_transfer.Saved);
    public Visibility CopyVisibility => Show(_transfer is { Direction: TransferDirection.FromPhone, Text: not null });
    public Visibility OpenLinkVisibility => Show(CopyVisibility == Visibility.Visible && Link is not null);
    public Visibility RemoveVisibility => Show(_transfer.State != TransferState.Running);

    /// <summary>Yalnızca web adresleri açılır; "file:" ya da program çalıştıran adresler bağlantı sayılmaz.</summary>
    public string? Link =>
        _transfer.Text is { } text && !text.Any(char.IsWhiteSpace) &&
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme is "http" or "https") ? uri.AbsoluteUri : null;

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
