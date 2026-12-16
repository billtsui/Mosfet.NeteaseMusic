namespace Mosfet.NeteaseMusic.Utils;

public class FileUtils
{
    public static List<FileInfo> ReadFileList(string path,string[] extension)
    {
        var directoryInfo = new DirectoryInfo(path);
        if (!directoryInfo.Exists) return [];

        var fileInfoList = directoryInfo.GetFiles();
        if (fileInfoList.Length == 0) return [];

        return fileInfoList.Where(f => extension.Contains(f.Extension)).ToList();
    }
}