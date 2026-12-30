namespace ScanDrop.Core;

public static class SizeText
{
    public static string Format(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return value.ToString(unit == 0 || value >= 100 ? "0" : "0.#", Lang.Culture) + " " + units[unit];
    }
}
