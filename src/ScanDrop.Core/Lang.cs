using System.Globalization;

namespace ScanDrop.Core;

public enum AppLanguage { Turkish, English }

/// <summary>Her metin kodda iki diliyle yan yana durur: <c>Lang.T("Dosya seç", "Choose files")</c>.</summary>
public static class Lang
{
    private static readonly AsyncLocal<AppLanguage?> Scoped = new();
    private static AppLanguage _current = AppLanguage.Turkish;

    public static AppLanguage Current { get => Scoped.Value ?? _current; set => _current = value; }

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Current == AppLanguage.English ? "en-US" : "tr-TR");

    public static string T(string turkish, string english) => Current == AppLanguage.English ? english : turkish;

    /// <summary>Windows Türkçe ise Türkçe, değilse İngilizce.</summary>
    public static AppLanguage Detect() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? AppLanguage.Turkish : AppLanguage.English;

    /// <summary>Dili yalnızca o anki akış için değiştirir; testler birbirini etkilemez.</summary>
    public static IDisposable Use(AppLanguage language)
    {
        var previous = Scoped.Value;
        Scoped.Value = language;
        return new Restore(previous);
    }

    private sealed class Restore(AppLanguage? previous) : IDisposable
    {
        public void Dispose() => Scoped.Value = previous;
    }
}
