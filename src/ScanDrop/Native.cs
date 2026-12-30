using System.Runtime.InteropServices;

namespace ScanDrop;

internal static partial class Native
{
    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string? className, string title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint flags);

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);

    public static void SetDarkTitleBar(nint window, bool dark)
    {
        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(window, 20, ref value, sizeof(int));
    }

    public static void BringToFront(string title)
    {
        var window = FindWindow(null, title);
        if (window == 0) return;
        if (IsIconic(window)) ShowWindow(window, 9);
        SetForegroundWindow(window);
    }

    /// <summary>Aktarım sürerken bilgisayar kendiliğinden uykuya geçmesin.</summary>
    public static void KeepAwake(bool awake) => SetThreadExecutionState(awake ? 0x80000001 : 0x80000000);

    public static string DownloadsFolder()
    {
        var result = SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out var pointer);
        try
        {
            return result == 0 && Marshal.PtrToStringUni(pointer) is { } path
                ? path
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        finally { Marshal.FreeCoTaskMem(pointer); }
    }
}
