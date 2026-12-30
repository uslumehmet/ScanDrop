using System.ComponentModel;
using System.Diagnostics;
using ScanDrop.Core;

namespace ScanDrop;

/// <summary>
/// Windows'un ilk açılıştaki sorusuna "İptal" denirse telefon bağlanamaz.
/// Kullanıcı düğmeye basarsa yalnızca bu program ve yalnızca yerel ağ için izin eklenir.
/// </summary>
internal static class Firewall
{
    public const string Argument = "--guvenlik-duvari";

    /// <returns>Kural eklendiyse true; kullanıcı yönetici onayını reddederse false.</returns>
    public static async Task<bool> RequestAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, Argument) { UseShellExecute = true, Verb = "runas" });
            if (process is null) return false;
            await process.WaitForExitAsync();
            return process.ExitCode == 0;
        }
        catch (Win32Exception) { return false; }
    }

    public static int AddRule()
    {
        var program = "program=" + Environment.ProcessPath;
        // "İptal" denince Windows engelleme kuralı ekler ve engel izinden üstündür; önce o kaldırılır.
        Netsh("delete", "rule", "name=all", "dir=in", program);
        return Netsh("add", "rule", "name=" + AppInfo.Name, "dir=in", "action=allow", program,
            "protocol=TCP", "remoteip=localsubnet", "profile=any");
    }

    private static int Netsh(params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe")) { CreateNoWindow = true };
        foreach (var argument in (string[])["advfirewall", "firewall", .. arguments]) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode;
    }
}
