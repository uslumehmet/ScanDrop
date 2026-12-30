using System.Windows;
using ScanDrop.Core;

namespace ScanDrop;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Yönetici izniyle açılan ikinci kopya yalnızca güvenlik duvarı kuralını ekler ve kapanır.
        if (e.Args is [Firewall.Argument])
        {
            Shutdown(Firewall.AddRule());
            return;
        }

        _single = new Mutex(true, @"Local\ScanDrop", out var first);
        if (!first)
        {
            Native.BringToFront(AppInfo.Name);
            Shutdown();
            return;
        }

        var settings = AppSettings.Load(AppSettings.DefaultPath);
        Lang.Current = settings.Language ?? Lang.Detect();
        Theme.Apply();
        Texts.Apply();
        // "--yerel": yalnızca bu bilgisayardan denemek için; ağa açılmaz.
        new MainWindow(settings, localOnly: e.Args.Contains("--yerel")).Show();
    }
}
