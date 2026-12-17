using System.Buffers;
using System.Buffers.Text;
using System.Text.Json;
using Mosfet.NeteaseMusic.Entities;
using Mosfet.NeteaseMusic.Utils;

namespace Mosfet.NeteaseMusic.Chain;

public class MetaContentHandler : AbstractHandler
{
    private static readonly byte[] MetaKey =
        { 0x23, 0x31, 0x34, 0x6C, 0x6A, 0x6B, 0x5F, 0x21, 0x5C, 0x5D, 0x26, 0x30, 0x55, 0x3C, 0x27, 0x28 };

    private const int StackThreshold = 4096;
    private const int HeaderPrefixLength = 22; // "163 key(Don't modify):"

    public override void Handle(FileInfo file, FileStream fs, byte[] rc4KeyDataArray, byte[] pictureDataArray, NcmObject ncmObject)
    {
        var metaLength = ncmObject.MetaLength;
        if (metaLength <= HeaderPrefixLength)
            throw new InvalidDataException($"Invalid metadata length: {metaLength}");

        byte[]? rentedRaw = null;
        byte[]? rentedDecrypted = null;
        try
        {
            Span<byte> raw = metaLength <= StackThreshold
                ? stackalloc byte[metaLength]
                : (rentedRaw = ArrayPool<byte>.Shared.Rent(metaLength)).AsSpan(0, metaLength);

            fs.ReadExactly(raw);
            // 按字节对 0x63 异或
            RC4.XorInPlace(raw, 0x63);

            // 去除固定字符 "163 key(Don't modify):" 前 22 个字节并就地 Base64 解码
            var b64Span = raw[HeaderPrefixLength..];
            var status = Base64.DecodeFromUtf8InPlace(b64Span, out var b64DecodedLen);
            if (status != OperationStatus.Done)
                throw new InvalidDataException($"Failed to decode metadata base64: {status}");

            Span<byte> decrypted = b64DecodedLen <= StackThreshold
                ? stackalloc byte[b64DecodedLen]
                : (rentedDecrypted = ArrayPool<byte>.Shared.Rent(b64DecodedLen)).AsSpan(0, b64DecodedLen);

            var decryptedLen = AESUtil.DecryptEcb(b64Span[..b64DecodedLen], MetaKey, decrypted);
            ReadOnlySpan<byte> jsonSpan = decrypted[..decryptedLen];

            // 去除开头固定 "music:" 前缀
            ReadOnlySpan<byte> musicPrefix = "music:"u8;
            if (jsonSpan.StartsWith(musicPrefix))
                jsonSpan = jsonSpan[musicPrefix.Length..];

            ncmObject.NeteaseCopyrightData =
                JsonSerializer.Deserialize(jsonSpan, NcmJsonContext.Default.NeteaseCopyrightData) ??
                throw new InvalidOperationException("Failed to deserialize NCM metadata.");
        }
        finally
        {
            if (rentedRaw is not null) ArrayPool<byte>.Shared.Return(rentedRaw);
            if (rentedDecrypted is not null) ArrayPool<byte>.Shared.Return(rentedDecrypted);
        }

        base.Handle(file, fs, rc4KeyDataArray, pictureDataArray, ncmObject);
    }
}
