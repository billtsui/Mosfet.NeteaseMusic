using System.Buffers;
using Mosfet.NeteaseMusic.Entities;
using Mosfet.NeteaseMusic.Utils;

namespace Mosfet.NeteaseMusic.Chain;

public class Rc4KeyHandler : AbstractHandler
{
    private static readonly byte[] CoreKey =
        { 0x68, 0x7A, 0x48, 0x52, 0x41, 0x6D, 0x73, 0x6F, 0x35, 0x6B, 0x49, 0x6E, 0x62, 0x61, 0x78, 0x57 };

    private const int StackThreshold = 256;

    public override void Handle(FileInfo file, FileStream fs, byte[] aesDataArray, byte[] pictureDataArray, NcmObject ncmObject)
    {
        var rc4KeyLength = ncmObject.Rc4KeyLength;
        if (rc4KeyLength <= 0)
            throw new InvalidDataException($"Invalid RC4 key length: {rc4KeyLength}");

        byte[]? rentedEncrypted = null;
        byte[]? rentedDecrypted = null;
        try
        {
            Span<byte> encrypted = rc4KeyLength <= StackThreshold
                ? stackalloc byte[rc4KeyLength]
                : (rentedEncrypted = ArrayPool<byte>.Shared.Rent(rc4KeyLength)).AsSpan(0, rc4KeyLength);

            fs.ReadExactly(encrypted);
            RC4.XorInPlace(encrypted, 0x64);

            Span<byte> decrypted = rc4KeyLength <= StackThreshold
                ? stackalloc byte[rc4KeyLength]
                : (rentedDecrypted = ArrayPool<byte>.Shared.Rent(rc4KeyLength)).AsSpan(0, rc4KeyLength);

            var decryptedLen = AESUtil.DecryptEcb(encrypted, CoreKey, decrypted);
            var keyLen = decryptedLen - 17;
            if (keyLen <= 0 || keyLen > aesDataArray.Length)
                throw new InvalidDataException($"Invalid decrypted RC4 key length: {keyLen}");

            ncmObject.Rc4KeyLength = keyLen;
            decrypted.Slice(17, keyLen).CopyTo(aesDataArray);
        }
        finally
        {
            if (rentedEncrypted is not null) ArrayPool<byte>.Shared.Return(rentedEncrypted);
            if (rentedDecrypted is not null) ArrayPool<byte>.Shared.Return(rentedDecrypted);
        }

        base.Handle(file, fs, aesDataArray, pictureDataArray, ncmObject);
    }
}
