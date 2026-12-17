using System.Buffers.Binary;
using System.Text;
using ATL;
using Mosfet.NeteaseMusic.Entities;
using Mosfet.NeteaseMusic.Utils;

namespace Mosfet.NeteaseMusic.Chain;

public class MusicDataHandler : AbstractHandler
{
    private const int StreamBufferSize = 256 * 1024;
    private const int MaxInMemoryAudioBytes = 64 * 1024 * 1024;
    private const int MaxFlacPictureBlockPayload = 16 * 1024 * 1024 - 1;

    public override void Handle(FileInfo file, FileStream fs, byte[] rc4KeyDataArray, byte[] pictureDataArray,
        NcmObject ncmObject)
    {
        var rc4 = ncmObject.Rc4 ??= new RC4();
        rc4.KSA(rc4KeyDataArray.AsSpan(0, ncmObject.Rc4KeyLength));

        var format = ncmObject.NeteaseCopyrightData!.Format;
        var outputDir = ncmObject.OutputDirectory ??
                        Path.Combine(file.Directory?.Parent?.FullName ?? file.DirectoryName!, "convert");
        var fileName = $"{Path.GetFileNameWithoutExtension(file.Name.AsSpan())}.{format}";
        var newFile = Path.Combine(outputDir, fileName);

        var remainingBytes = fs.Length - fs.Position;
        var imageLength = ncmObject.AlbumImageLength;
        var buffer = ncmObject.WorkBuffer ??= GC.AllocateUninitializedArray<byte>(StreamBufferSize);
        long totalBytes;

        if (imageLength > 0 &&
            format.Equals("flac", StringComparison.OrdinalIgnoreCase) &&
            remainingBytes >= 4 &&
            TryWriteFlacWithPicture(fs, rc4, newFile, remainingBytes, buffer,
                (ncmObject.RentedPictureBuffer ?? pictureDataArray).AsSpan(0, imageLength), out totalBytes))
        {
            ncmObject.MusicDataArrayLength = (int)Math.Min(totalBytes, int.MaxValue);
            base.Handle(file, fs, rc4KeyDataArray, pictureDataArray, ncmObject);
            return;
        }

        if (imageLength > 0 &&
            remainingBytes is > 0 and <= MaxInMemoryAudioBytes &&
            TryGetMimeType(format, out var mimeType))
        {
            var audioLen = (int)remainingBytes;
            var audioBuffer = ncmObject.AudioBuffer;
            if (audioBuffer is null || audioBuffer.Length < audioLen)
            {
                audioBuffer = GC.AllocateUninitializedArray<byte>(audioLen);
                ncmObject.AudioBuffer = audioBuffer;
            }

            fs.ReadExactly(audioBuffer.AsSpan(0, audioLen));
            rc4.PRGA(audioBuffer.AsSpan(0, audioLen), 0);
            totalBytes = audioLen;

            var picBytes = (ncmObject.RentedPictureBuffer ?? pictureDataArray)
                .AsSpan(0, imageLength)
                .ToArray();
            using var audioStream = new MemoryStream(audioBuffer, 0, audioLen, writable: false);

            var track = new Track(audioStream, mimeType);
            track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(picBytes));

            using var outStream = new FileStream(newFile, new FileStreamOptions
            {
                Mode = FileMode.Create,
                Access = FileAccess.ReadWrite,
                Share = FileShare.None,
                BufferSize = 128 * 1024,
                Options = FileOptions.SequentialScan,
                PreallocationSize = remainingBytes + imageLength
            });

            if (!track.SaveTo(outStream))
                throw new InvalidOperationException($"Failed to save audio file with embedded picture: {newFile}");
        }
        else
        {
            totalBytes = StreamDecryptToFile(fs, rc4, newFile, remainingBytes, buffer, ReadOnlySpan<byte>.Empty, 0);

            if (imageLength > 0)
            {
                var picBytes = (ncmObject.RentedPictureBuffer ?? pictureDataArray)
                    .AsSpan(0, imageLength)
                    .ToArray();
                var track = new Track(newFile);
                track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(picBytes));
                track.Save();
            }
        }

        ncmObject.MusicDataArrayLength = (int)Math.Min(totalBytes, int.MaxValue);

        base.Handle(file, fs, rc4KeyDataArray, pictureDataArray, ncmObject);
    }

    private static bool TryGetMimeType(string format, out string mimeType)
    {
        mimeType = format.ToLowerInvariant() switch
        {
            "mp3" => "audio/mp3",
            "wav" => "audio/wav",
            "aac" => "audio/aac",
            "ogg" => "audio/ogg",
            "m4a" => "audio/mp4",
            _ => string.Empty
        };
        return mimeType.Length > 0;
    }

    private static bool TryWriteFlacWithPicture(
        FileStream fs,
        RC4 rc4,
        string outputPath,
        long remainingBytes,
        byte[] workBuffer,
        ReadOnlySpan<byte> pictureData,
        out long totalBytesRead)
    {
        var mimeBytes = DetectImageMimeType(pictureData);
        var picturePayloadLen = 32 + mimeBytes.Length + pictureData.Length;
        if (picturePayloadLen > MaxFlacPictureBlockPayload)
        {
            totalBytesRead = 0;
            return false;
        }

        Span<byte> magic = stackalloc byte[4];
        fs.ReadExactly(magic);
        rc4.PRGA(magic, 0);
        totalBytesRead = 4;

        if (!magic.SequenceEqual("fLaC"u8))
        {
            fs.Seek(-4, SeekOrigin.Current);
            totalBytesRead = 0;
            return false;
        }

        using var outStream = new FileStream(outputPath, new FileStreamOptions
        {
            Mode = FileMode.Create,
            Access = FileAccess.Write,
            Share = FileShare.None,
            BufferSize = 128 * 1024,
            Options = FileOptions.SequentialScan,
            PreallocationSize = remainingBytes + 4 + picturePayloadLen
        });

        outStream.Write(magic);

        Span<byte> blockHeader = stackalloc byte[4];
        while (totalBytesRead + 4 <= remainingBytes)
        {
            fs.ReadExactly(blockHeader);
            rc4.PRGA(blockHeader, totalBytesRead);
            totalBytesRead += 4;

            var isLast = (blockHeader[0] & 0x80) != 0;
            var blockLen = (blockHeader[1] << 16) | (blockHeader[2] << 8) | blockHeader[3];

            if (isLast)
            {
                blockHeader[0] &= 0x7F;
            }

            outStream.Write(blockHeader);

            var left = blockLen;
            while (left > 0)
            {
                var toRead = Math.Min(left, workBuffer.Length);
                fs.ReadExactly(workBuffer.AsSpan(0, toRead));
                rc4.PRGA(workBuffer.AsSpan(0, toRead), totalBytesRead);
                outStream.Write(workBuffer, 0, toRead);
                totalBytesRead += toRead;
                left -= toRead;
            }

            if (isLast)
            {
                WriteFlacPictureBlock(outStream, mimeBytes, pictureData, picturePayloadLen);
                break;
            }
        }

        for (int len; (len = fs.Read(workBuffer, 0, workBuffer.Length)) > 0;)
        {
            rc4.PRGA(workBuffer.AsSpan(0, len), totalBytesRead);
            outStream.Write(workBuffer, 0, len);
            totalBytesRead += len;
        }

        return true;
    }

    private static void WriteFlacPictureBlock(
        FileStream outStream,
        ReadOnlySpan<byte> mimeBytes,
        ReadOnlySpan<byte> pictureData,
        int payloadLen)
    {
        Span<byte> header = stackalloc byte[4 + 8];
        // Bit 7 = 1 (last metadata block), type = 6 (PICTURE)
        header[0] = 0x86;
        header[1] = (byte)((payloadLen >> 16) & 0xFF);
        header[2] = (byte)((payloadLen >> 8) & 0xFF);
        header[3] = (byte)(payloadLen & 0xFF);

        // Picture type: 3 (Front cover)
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(4, 4), 3);
        // MIME type length
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(8, 4), (uint)mimeBytes.Length);
        outStream.Write(header);
        outStream.Write(mimeBytes);

        // Description length (0), Width (0), Height (0), Depth (0), Colors (0), Data length
        Span<byte> tail = stackalloc byte[24];
        tail.Clear();
        BinaryPrimitives.WriteUInt32BigEndian(tail.Slice(20, 4), (uint)pictureData.Length);
        outStream.Write(tail);
        outStream.Write(pictureData);
    }

    private static ReadOnlySpan<byte> DetectImageMimeType(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 8 && data[..4].SequenceEqual("\x89PNG"u8))
            return "image/png"u8;
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return "image/jpeg"u8;
        if (data.Length >= 6 && (data[..6].SequenceEqual("GIF87a"u8) || data[..6].SequenceEqual("GIF89a"u8)))
            return "image/gif"u8;
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp"u8;
        return "image/jpeg"u8;
    }

    private static long StreamDecryptToFile(
        FileStream fs,
        RC4 rc4,
        string outputPath,
        long remainingBytes,
        byte[] workBuffer,
        ReadOnlySpan<byte> prefix,
        long initialOffset)
    {
        var totalBytes = initialOffset;
        using var outStream = new FileStream(outputPath, new FileStreamOptions
        {
            Mode = FileMode.Create,
            Access = FileAccess.Write,
            Share = FileShare.None,
            BufferSize = 4096,
            Options = FileOptions.SequentialScan,
            PreallocationSize = remainingBytes > 0 ? remainingBytes : 0
        });

        if (!prefix.IsEmpty)
        {
            outStream.Write(prefix);
        }

        for (int len; (len = fs.Read(workBuffer, 0, workBuffer.Length)) > 0;)
        {
            rc4.PRGA(workBuffer.AsSpan(0, len), totalBytes);
            outStream.Write(workBuffer, 0, len);
            totalBytes += len;
        }

        return totalBytes;
    }
}
