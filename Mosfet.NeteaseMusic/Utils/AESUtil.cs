using System.Security.Cryptography;

namespace Mosfet.NeteaseMusic.Utils;

public class AESUtil
{
    [ThreadStatic]
    private static KeyCacheEntry? t_slot0;

    [ThreadStatic]
    private static KeyCacheEntry? t_slot1;

    private sealed class KeyCacheEntry
    {
        public readonly byte[] KeyRef;
        public readonly Aes AesInstance;

        public KeyCacheEntry(byte[] key)
        {
            KeyRef = key;
            AesInstance = Aes.Create();
            AesInstance.Key = key;
            AesInstance.Mode = CipherMode.ECB;
        }
    }

    private static Aes GetAesForKey(byte[] key)
    {
        if (t_slot0 is not null && ReferenceEquals(t_slot0.KeyRef, key))
        {
            return t_slot0.AesInstance;
        }

        if (t_slot1 is not null && ReferenceEquals(t_slot1.KeyRef, key))
        {
            return t_slot1.AesInstance;
        }

        var entry = new KeyCacheEntry(key);
        if (t_slot0 is null)
        {
            t_slot0 = entry;
        }
        else
        {
            t_slot1 = entry;
        }

        return entry.AesInstance;
    }

    public static byte[] Decrypt(byte[] dataToDecrypt, byte[] key)
    {
        var aesAlgorithm = GetAesForKey(key);
        return aesAlgorithm.DecryptEcb(dataToDecrypt, PaddingMode.PKCS7);
    }

    public static int DecryptEcb(ReadOnlySpan<byte> ciphertext, byte[] key, Span<byte> destination)
    {
        var aesAlgorithm = GetAesForKey(key);
        return aesAlgorithm.DecryptEcb(ciphertext, destination, PaddingMode.PKCS7);
    }
}
