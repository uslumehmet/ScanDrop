namespace ScanDrop.Core;

public static class DeviceName
{
    public static string From(string? userAgent)
    {
        var ua = userAgent ?? "";
        if (ua.Contains("iPhone")) return "iPhone";
        if (ua.Contains("iPad")) return "iPad";
        if (ua.Contains("Android")) return ua.Contains("Mobile") ? Lang.T("Android telefon", "Android phone") : "Android tablet";
        if (ua.Contains("Macintosh")) return Lang.T("iPad ya da Mac", "iPad or Mac"); // iPad kendini Mac olarak tanıtabiliyor
        return Lang.T("Cihaz", "Device");
    }
}
