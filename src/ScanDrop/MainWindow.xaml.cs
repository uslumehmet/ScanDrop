using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using ScanDrop.Core;

namespace ScanDrop;

public partial class MainWindow : Window
{
    private readonly TransferHub _hub = new();
    private readonly TransferServer _server;
    private readonly ReceivedFiles _received;
    private readonly AppSettings _settings;
    private readonly ObservableCollection<TransferRow> _rows = [];
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _networkDelay = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly SemaphoreSlim _starting = new(1, 1);
    private readonly bool _localOnly;

    private IReadOnlyList<LanAddress> _networks = [];
    private LanAddress? _network;
    private string _folder;
    private bool _qrRequested;
    private bool _awake;
    private bool _closing;

    public MainWindow(AppSettings settings, bool localOnly)
    {
        InitializeComponent();
        _settings = settings;
        Title = AppInfo.Name;
        _localOnly = localOnly;
        _folder = _settings.Folder ?? Native.DownloadsFolder();
        _received = new ReceivedFiles(_hub, ReceivedFiles.DefaultFolder);
        _server = new TransferServer(_hub, () => _received.Folder, AppInfo.HelperPage);
        TransferList.ItemsSource = _rows;
        ShowFolder();
        MarkDrop(false);
        ClipboardImage.DeleteAll();
        _received.Restore();

        SourceInitialized += (_, _) => Theme.ApplyTitleBar(this);
        Loaded += async (_, _) => await ConnectToNetworkAsync();
        _refresh.Tick += (_, _) => Refresh();
        _refresh.Start();
        _networkDelay.Tick += async (_, _) => { _networkDelay.Stop(); await ConnectToNetworkAsync(); };

        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
    }

    /* ---- Ağ ---- */

    private void OnNetworkChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => { _networkDelay.Stop(); _networkDelay.Start(); });

    /// <summary>Kullandığı adres hâlâ varsa dokunmaz; yoksa en uygun ağda sunucuyu yeniden başlatır.</summary>
    private async Task ConnectToNetworkAsync(LanAddress? wanted = null)
    {
        await _starting.WaitAsync();
        try
        {
            if (_closing) return;
            _networks = _localOnly ? [new LanAddress(IPAddress.Loopback, NetworkKind.ThisComputer)] : LanAddress.Find();
            var current = _networks.FirstOrDefault(n => n.Address.Equals(_server.Address));
            var next = wanted ?? current ?? _networks.FirstOrDefault();

            if (next is null)
            {
                await _server.StopAsync();
                ShowQr(null);
                return;
            }
            if (!next.Address.Equals(_server.Address) || !_server.IsRunning) await _server.StartAsync(next.Address);
            ShowQr(next);
        }
        catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException or InvalidOperationException)
        {
            // Ağ tam değişirken adres kaybolabilir; ağ oturunca bir daha denenir.
            ShowQr(null);
            _networkDelay.Start();
        }
        finally { _starting.Release(); }
    }

    private void ShowQr(LanAddress? network)
    {
        _network = network;
        QrCard.Visibility = network is null ? Visibility.Collapsed : Visibility.Visible;
        ConnectTitle.Text = network is null ? Lang.T("Bilgisayar bir ağa bağlı değil", "This computer is not on a network")
            : Lang.T("Telefonunun kamerasıyla okut", "Scan with your phone's camera");
        ConnectHint.Text = network is null
            ? Lang.T("Wi-Fi'a bağlan ya da telefonunun internetini bu bilgisayara paylaştır. Karekod kendiliğinden çıkar.",
                "Connect to Wi-Fi or share your phone's internet with this computer. The QR code appears by itself.")
            : Lang.T("Telefonda açılan sayfadan dosya gönderip alırsın. Uygulama kurmana gerek yok.",
                "Send and receive files on the page that opens. There is no app to install.");
        NetworkText.Text = network is null ? "" : Lang.T("Telefon da aynı ağda olmalı: ", "The phone must be on the same network: ") + network;
        NextNetworkButton.Visibility = _networks.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        QrView.Source = network is null ? null : QrImage.Create(_server.ConnectUrl);
    }

    private async void OnNextNetwork(object sender, RoutedEventArgs e)
    {
        if (_networks.Count == 0) return;
        var index = _networks.ToList().FindIndex(n => n.Address.Equals(_server.Address));
        await ConnectToNetworkAsync(_networks[(index + 1) % _networks.Count]);
    }

    /* ---- Ekranı güncel tutma ---- */

    private void Refresh()
    {
        var snapshot = _hub.Snapshot();

        var ids = snapshot.Transfers.Select(t => t.Id).ToHashSet();
        for (var i = _rows.Count - 1; i >= 0; i--) if (!ids.Contains(_rows[i].Id)) _rows.RemoveAt(i);
        var known = _rows.ToDictionary(r => r.Id);
        foreach (var transfer in snapshot.Transfers)
        {
            if (known.TryGetValue(transfer.Id, out var row)) row.Transfer = transfer;
            else _rows.Insert(0, new TransferRow(transfer)); // En yeni üstte
        }
        var unsaved = _rows.Count(r => r.IsUnsaved);
        var canClear = snapshot.Transfers.Any(t => t.CanClear);
        SaveAllButton.Visibility = SaveAllText.Visibility = unsaved > 1 ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = canClear ? Visibility.Visible : Visibility.Collapsed;
        ListBar.Visibility = unsaved > 1 || canClear ? Visibility.Visible : Visibility.Collapsed;
        SaveAllText.Text = Lang.T($"{unsaved} dosya indirilmeyi bekliyor", $"{unsaved} files are waiting to be downloaded");
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Telefonun ekranı kilitlenince karekoda geri dönülmez; yalnızca durum yazısı değişir.
        var connected = snapshot.Device is not null;
        var showTransfers = connected && !_qrRequested;
        TransferView.Visibility = showTransfers ? Visibility.Visible : Visibility.Collapsed;
        ConnectView.Visibility = showTransfers ? Visibility.Collapsed : Visibility.Visible;
        BackButton.Visibility = RenewButton.Visibility = connected ? Visibility.Visible : Visibility.Collapsed;
        if (connected)
            DeviceText.Text = snapshot.DeviceOnline
                ? Lang.T($"{snapshot.Device} bağlı", $"{snapshot.Device} connected")
                : Lang.T($"{snapshot.Device} şu an uzakta, telefondaki sayfayı aç", $"{snapshot.Device} is away, open the page on the phone");

        var running = snapshot.Transfers.Any(t => t.State == TransferState.Running);
        if (running != _awake) Native.KeepAwake(_awake = running);
    }

    private void OnShowQr(object sender, RoutedEventArgs e) { _qrRequested = true; Refresh(); }
    private void OnBack(object sender, RoutedEventArgs e) { _qrRequested = false; Refresh(); }

    private void OnRenew(object sender, RoutedEventArgs e)
    {
        _hub.RenewToken();
        _qrRequested = false;
        if (_server.IsRunning) QrView.Source = QrImage.Create(_server.ConnectUrl);
        Refresh();
    }

    /* ---- Telefona gönderme ---- */

    /// <summary>Klasör gelirse içindeki dosyalar tek tek eklenir.</summary>
    private async Task ShareAsync(IReadOnlyList<string> paths)
    {
        IReadOnlyList<string>? files;
        try { files = await Task.Run(() => FileList.Expand(paths)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { files = paths; } // Aşağıda tek tek bildirilir
        if (files is null or [])
        {
            MessageBox.Show(this, files is null
                ? Lang.T($"Tek seferde en çok {FileList.Limit} dosya gönderilebilir. Klasörü parça parça bırak.", $"You can send up to {FileList.Limit} files at once. Drop the folder in smaller parts.")
                : Lang.T("Bu klasörde gönderilecek dosya yok.", "There are no files to send in this folder."), AppInfo.Name);
            return;
        }

        var skipped = new List<string>();
        foreach (var path in files)
        {
            try { _hub.ShareFile(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipped.Add(Path.GetFileName(path)); }
        }
        Refresh();
        if (skipped.Count > 0)
            MessageBox.Show(this, Lang.T("Bunlar eklenemedi:", "These could not be added:") + "\n" + string.Join("\n", skipped.Take(10)),
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private bool CanDrop(DragEventArgs e) => TransferView.IsVisible && e.Data.GetDataPresent(DataFormats.FileDrop);

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var can = CanDrop(e);
        e.Effects = can ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        if (can) MarkDrop(true);
    }

    private void OnDragLeave(object sender, DragEventArgs e) => MarkDrop(false);

    private void OnDrop(object sender, DragEventArgs e)
    {
        MarkDrop(false);
        e.Handled = true;
        if (CanDrop(e) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            Dispatcher.BeginInvoke(() => ShareAsync(paths)); // Dosya Gezgini beklemesin
    }

    private void MarkDrop(bool over)
    {
        if (over) DropArea.SetResourceReference(Border.BorderBrushProperty, "MorYazi");
        else DropArea.BorderBrush = System.Windows.Media.Brushes.Transparent;
        DropTitle.Text = over ? Lang.T("Bırak, telefona gitsin", "Drop to send to the phone") : Lang.T("Dosyaları buraya bırak", "Drop files here");
    }

    /// <summary>Ctrl+V: dosya ve resim doğrudan telefona gider, metin kutuya yapışır.</summary>
    private async void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control || !TransferView.IsVisible) return;
        try
        {
            if (Clipboard.ContainsFileDropList())
            {
                e.Handled = true;
                await ShareAsync([.. Clipboard.GetFileDropList().Cast<string>()]);
            }
            else if (Clipboard.ContainsText())
            {
                if (MessageInput.IsKeyboardFocused) return; // Kutu kendisi yapıştırır
                e.Handled = true;
                MessageInput.Focus();
                MessageInput.Paste();
            }
            else if (ClipboardImage.Exists)
            {
                e.Handled = true;
                if (ClipboardImage.SaveToFile() is { } image) await ShareAsync([image]);
            }
        }
        catch (Exception x) when (x is COMException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Lang.T("Yapıştırılamadı. Yeniden kopyalayıp dene.", "Could not paste. Copy it again and retry."), AppInfo.Name);
        }
    }

    private async void OnPickFiles(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Multiselect = true, Title = Lang.T("Telefona gidecek dosyaları seç", "Choose files to send to the phone") };
        if (dialog.ShowDialog(this) == true) await ShareAsync(dialog.FileNames);
    }

    private void OnSendText(object sender, RoutedEventArgs e)
    {
        var text = MessageInput.Text.Trim();
        MessageInput.Focus();
        if (text.Length == 0) return;
        _hub.ShareText(text);
        MessageInput.Clear();
        Refresh();
    }

    private void OnTextKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) OnSendText(sender, e);
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) =>
        TextPlaceholder.Visibility = MessageInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    /* ---- Liste düğmeleri ---- */

    private static TransferRow Row(object sender) => (TransferRow)((FrameworkElement)sender).DataContext;

    private async void OnSave(object sender, RoutedEventArgs e) => await SaveAsync([Row(sender).Id]);

    private async void OnSaveAll(object sender, RoutedEventArgs e)
    {
        SaveAllButton.IsEnabled = false;
        await SaveAsync(UnsavedIds());
        SaveAllButton.IsEnabled = true;
    }

    private List<long> UnsavedIds() => [.. _rows.Reverse().Where(r => r.IsUnsaved).Select(r => r.Id)];

    /// <returns>Hepsi indirildiyse true.</returns>
    private async Task<bool> SaveAsync(IReadOnlyList<long> ids)
    {
        var folder = _folder;
        // Başka bir diske taşımak uzun sürebilir; pencere donmasın.
        var failed = await Task.Run(() => ids.Count(id =>
        {
            try { _received.Save(id, folder); return false; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
        }));
        Refresh();
        if (failed == 0) return true;
        MessageBox.Show(this, Lang.T($"{failed} dosya indirilemedi. Diskte yer olduğuna bak ya da “Kayıt yerini değiştir” ile başka bir klasör seç.",
            $"{failed} file(s) could not be downloaded. Check the free disk space or pick another folder with “Change save location”."),
            AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    private void OnReveal(object sender, RoutedEventArgs e)
    {
        if (Row(sender).Transfer.Path is not { } path) return;
        if (File.Exists(path)) Process.Start("explorer.exe", $"/select,\"{path}\"");
        else MessageBox.Show(this, Lang.T("Dosya artık bu yerde değil. Taşınmış ya da silinmiş olabilir.", "The file is no longer there. It may have been moved or deleted."), AppInfo.Name);
    }

    private async void OnCopy(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        try { Clipboard.SetText(Row(sender).Transfer.Text!); button.Content = Lang.T("Kopyalandı", "Copied"); }
        catch (COMException) { button.Content = Lang.T("Kopyalanamadı", "Could not copy"); } // Pano başka programca kilitli
        await Task.Delay(1500);
        button.SetResourceReference(ContentProperty, "T.Kopyala");
    }

    private void OnOpenLink(object sender, RoutedEventArgs e)
    {
        if (Row(sender).Link is { } link) Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
    }

    private void OnClear(object sender, RoutedEventArgs e) { _hub.Clear(); Refresh(); }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        try { _received.Remove(Row(sender).Id); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Lang.T("Dosya şu an kullanılıyor, silinemedi.", "The file is in use and could not be deleted."), AppInfo.Name);
        }
        Refresh();
    }

    /* ---- Kayıt klasörü ---- */

    private void ShowFolder()
    {
        FolderText.Text = Lang.T("Kayıt yeri: ", "Save location: ") + _folder;
        FolderText.ToolTip = _folder;
    }

    private void OnChangeFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Lang.T("Telefondan gelenler nereye kaydedilsin?", "Where should files from the phone be saved?") };
        if (Directory.Exists(_folder)) dialog.InitialDirectory = _folder;
        if (dialog.ShowDialog(this) != true) return;
        _folder = dialog.FolderName;
        ShowFolder();
        _settings.Folder = _folder;
        SaveSettings();
    }

    private void SaveSettings()
    {
        try { _settings.Save(AppSettings.DefaultPath); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Lang.T("Seçimin şimdilik geçerli, ama kaydedilemedi. Program yeniden açılınca eskisine döner.",
                "Your choice works for now but could not be saved. It will be reset the next time the app opens."), AppInfo.Name);
        }
    }

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { _folder } });
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Lang.T("Bu klasör açılamıyor. “Kayıt yerini değiştir” ile başka bir klasör seç.", "This folder cannot be opened. Pick another one with “Change save location”."), AppInfo.Name);
        }
    }

    /* ---- Dil, yardım, tema, kapanış ---- */

    private void OnSwitchLanguage(object sender, RoutedEventArgs e)
    {
        Lang.Current = Lang.Current == AppLanguage.Turkish ? AppLanguage.English : AppLanguage.Turkish;
        Texts.Apply();
        ShowQr(_network);
        ShowFolder();
        MarkDrop(false);
        foreach (var row in _rows) row.LanguageChanged();
        Refresh();
        _settings.Language = Lang.Current;
        SaveSettings();
    }

    private async void OnHelp(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            Lang.T(
                "Sırayla bak:\n\n" +
                "1. Telefon ve bilgisayar aynı Wi-Fi'da mı? Telefonda VPN açıksa kapat.\n\n" +
                "2. Okul, kafe ve misafir ağları cihazların birbirini görmesini engelleyebilir. " +
                "O zaman telefonunun internetini bu bilgisayara paylaştır.\n\n" +
                "3. Windows bu programı engelliyor olabilir.\n\n" +
                "Windows'a izin eklensin mi? İzin yalnızca bu program ve yalnızca kendi ağın için olur. " +
                "Windows senden onay ister.",
                "Check these in order:\n\n" +
                "1. Are the phone and the computer on the same Wi-Fi? Turn off any VPN on the phone.\n\n" +
                "2. School, café and guest networks may keep devices from seeing each other. " +
                "In that case, share your phone's internet with this computer.\n\n" +
                "3. Windows may be blocking this app.\n\n" +
                "Add a Windows permission? It only covers this app and only your own network. " +
                "Windows will ask you to confirm."),
            Lang.T("Telefon bağlanamıyor", "Phone can't connect"), MessageBoxButton.YesNo, MessageBoxImage.None, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        HelpButton.IsEnabled = false;
        var added = await Firewall.RequestAsync();
        HelpButton.IsEnabled = true;
        MessageBox.Show(this, added
            ? Lang.T("İzin eklendi. Karekodu yeniden okut.", "Permission added. Scan the QR code again.")
            : Lang.T("İzin eklenmedi. Yönetici onayı gerekiyor.", "Permission was not added. Administrator approval is needed."), AppInfo.Name);
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General) Dispatcher.BeginInvoke(() => { Theme.Apply(); Theme.ApplyTitleBar(this); });
    }

    protected override async void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_closing) return;
        if (_awake && MessageBox.Show(this, Lang.T("Bir dosya hâlâ aktarılıyor. Kapatırsan yarıda kalır.", "A file is still being transferred. Closing now will interrupt it."), AppInfo.Name,
                MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK)
        {
            e.Cancel = true;
            return;
        }

        var unsaved = UnsavedIds();
        var answer = unsaved.Count == 0 ? MessageBoxResult.No : MessageBox.Show(this,
            Lang.T($"{unsaved.Count} dosyayı henüz indirmedin. Şimdi indirilsin mi?\n\nHayır dersen silinmez, programı yeniden açınca listede durur.",
                $"You have {unsaved.Count} file(s) you haven't downloaded. Download now?\n\nIf you choose No, they are kept and listed the next time you open the app."),
            AppInfo.Name, MessageBoxButton.YesNoCancel, MessageBoxImage.None, MessageBoxResult.Yes);

        // Sunucu düzgün dursun ve yarım dosyalar silinsin diye pencere önce gizlenir, sonra kapanır.
        e.Cancel = true;
        if (answer == MessageBoxResult.Cancel) return;
        if (answer == MessageBoxResult.Yes)
        {
            IsEnabled = false;
            var saved = await SaveAsync(unsaved);
            IsEnabled = true;
            if (!saved) return;
        }
        _closing = true;
        Hide();
        _refresh.Stop();
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        _hub.RenewToken();
        try { await _server.StopAsync(); } catch (OperationCanceledException) { }
        Native.KeepAwake(false);
        ClipboardImage.DeleteAll();
        Application.Current.Shutdown();
    }
}
