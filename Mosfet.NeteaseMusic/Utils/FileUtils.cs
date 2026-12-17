namespace Mosfet.NeteaseMusic.Utils;

public class FileUtils
{
    public static List<FileInfo> ReadFileList(string path, string[] extension)
    {
        var directoryInfo = new DirectoryInfo(path);
        if (!directoryInfo.Exists) return [];

        var result = new List<FileInfo>();
        foreach (var file in directoryInfo.EnumerateFiles())
        {
            foreach (var ext in extension)
            {
                if (file.Extension.Equals(ext, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(file);
                    break;
                }
            }
        }

        return result;
    }

    public static HashSet<string> ReadFileNamesWithoutExtension(string path, ReadOnlySpan<string> extensions)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var result = new HashSet<string>(comparer);
        if (!Directory.Exists(path)) return result;

        foreach (var filePath in Directory.EnumerateFiles(path))
        {
            var ext = Path.GetExtension(filePath.AsSpan());
            foreach (var targetExt in extensions)
            {
                if (ext.Equals(targetExt, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(Path.GetFileNameWithoutExtension(filePath));
                    break;
                }
            }
        }

        return result;
    }
}
