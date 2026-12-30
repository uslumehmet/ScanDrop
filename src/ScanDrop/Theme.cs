using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace ScanDrop;

/// <summary>Windows'un açık/koyu ayarını izler.</summary>
internal static class Theme
{
    private static readonly Dictionary<string, (string Light, string Dark)> Colors = new()
    {
        ["Zemin"] = ("#FFFFFF", "#0E0E0E"),
        ["Yuzey"] = ("#F5F4F6", "#1A1A1A"),
        ["Nokta"] = ("#CFCAD6", "#3C3C3C"),
        ["Cizgi"] = ("#DDDAE1", "#343434"),
        ["Yazi"] = ("#161616", "#F2F2F2"),
        ["Soluk"] = ("#5E5B63", "#A9A9A9"),
        ["Mor"] = ("#603699", "#5F3A94"),
        ["MorUstu"] = ("#6F43AB", "#6E47A6"),
        ["MorYazi"] = ("#603699", "#BB9BEA"),
        ["Hata"] = ("#B3261E", "#FF8A80"),
    };

    public static bool IsDark =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    public static void Apply()
    {
        var dark = IsDark;
        foreach (var (key, color) in Colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? color.Dark : color.Light));
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }
    }

    public static void ApplyTitleBar(Window window) =>
        Native.SetDarkTitleBar(new WindowInteropHelper(window).Handle, IsDark);
}
