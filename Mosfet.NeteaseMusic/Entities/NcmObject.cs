using Mosfet.NeteaseMusic.Utils;

namespace Mosfet.NeteaseMusic.Entities;

public class NcmObject
{
    public string? FileName { get; init; }

    public string? OutputDirectory { get; init; }

    public int Rc4KeyLength { get; set; }

    public int MetaLength { get; set; }

    public int MusicDataArrayLength { get; set; }
    public int AlbumImageLength { get; set; }

    public NeteaseCopyrightData? NeteaseCopyrightData { get; set; }

    internal byte[]? WorkBuffer { get; set; }
    internal byte[]? AudioBuffer { get; set; }
    internal byte[]? RentedPictureBuffer { get; set; }
    internal RC4? Rc4 { get; set; }

    internal static string FormatSize(long bytes) => bytes switch
    {
        <= 0 => "-",
        < 1024 => $"{bytes} B",
        < 10 * 1024 => $"{bytes / 1024.0:F1} KB",
        < 1024 * 1024 => $"{bytes / 1024.0:F0} KB",
        _ => $"{bytes / (1024.0 * 1024.0):F1} MB"
    };

    public override string ToString()
    {
        var format = (NeteaseCopyrightData?.Format ?? "?").ToUpperInvariant();
        var name = Path.GetFileNameWithoutExtension(FileName ?? string.Empty);
        return $"{format,-4}  {FormatSize(MusicDataArrayLength),8}  {FormatSize(AlbumImageLength),8}  {name}";
    }
}
