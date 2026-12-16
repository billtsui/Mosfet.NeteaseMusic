using System.Security.Cryptography;

namespace Mosfet.NeteaseMusic.Utils;

public class AESUtil
{
    public static byte[] Decrypt(byte[] dataToDecrypt, byte[] key)
    {
        using var aesAlgorithm = Aes.Create();
        aesAlgorithm.Key = key;
        aesAlgorithm.Mode = CipherMode.ECB;

        return aesAlgorithm.DecryptEcb(dataToDecrypt,PaddingMode.PKCS7);
    }
}