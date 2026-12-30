namespace ScanDrop.Core;

public static class FileList
{
    /// <summary>Yanlışlıkla bütün bir disk bırakılırsa telefondaki liste dolmasın.</summary>
    public const int Limit = 500;

    private static readonly EnumerationOptions Inside = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    /// <summary>Klasörlerin yerine içlerindeki dosyaları koyar. Sınır aşılırsa null döner.</summary>
    public static IReadOnlyList<string>? Expand(IEnumerable<string> paths, int limit = Limit)
    {
        var files = paths
            .SelectMany(path => Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", Inside) : [path])
            .Take(limit + 1)
            .ToList();
        return files.Count > limit ? null : files;
    }
}
