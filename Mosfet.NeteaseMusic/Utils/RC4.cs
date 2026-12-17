using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Mosfet.NeteaseMusic.Utils;

public class RC4
{
    private readonly byte[] _box = new byte[256];
    private readonly byte[] _keyStream = new byte[256];

    public void KSA(byte[] key) => KSA((ReadOnlySpan<byte>)key);

    public void KSA(ReadOnlySpan<byte> key)
    {
        var len = key.Length;
        for (var i = 0; i < 256; i++) _box[i] = (byte)i;

        for (int i = 0, j = 0; i < 256; i++)
        {
            j = (j + _box[i] + key[i % len]) & 0xff;
            (_box[i], _box[j]) = (_box[j], _box[i]);
        }

        // NCM's PRGA does not mutate _box, so the keystream repeats every 256 bytes.
        for (var k = 0; k < 256; k++)
        {
            var i = (k + 1) & 0xff;
            var j = (_box[i] + i) & 0xff;
            _keyStream[k] = _box[(_box[i] + _box[j]) & 0xff];
        }
    }

    public void PRGA(byte[] data, int length) => PRGA(data.AsSpan(0, length), 0);

    public void PRGA(Span<byte> data, long streamOffset = 0)
    {
        var length = data.Length;
        if (length == 0) return;

        var pos = 0;

        // Align to a 256-byte keystream boundary first.
        while (pos < length && ((streamOffset + pos) & 0xff) != 0)
        {
            data[pos] ^= _keyStream[(int)((streamOffset + pos) & 0xff)];
            pos++;
        }

        ref byte dataRef = ref MemoryMarshal.GetReference(data);
        ref byte keyRef = ref MemoryMarshal.GetReference(_keyStream.AsSpan());

        if (Vector.IsHardwareAccelerated && Vector<byte>.Count <= 256)
        {
            var vecSize = Vector<byte>.Count;
            while (length - pos >= 256)
            {
                for (var v = 0; v < 256; v += vecSize)
                {
                    ref byte dst = ref Unsafe.Add(ref dataRef, pos + v);
                    var dVec = Unsafe.ReadUnaligned<Vector<byte>>(ref dst);
                    var kVec = Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.Add(ref keyRef, v));
                    Unsafe.WriteUnaligned(ref dst, dVec ^ kVec);
                }

                pos += 256;
            }

            var keyOffset = 0;
            while (length - pos >= vecSize)
            {
                ref byte dst = ref Unsafe.Add(ref dataRef, pos);
                var dVec = Unsafe.ReadUnaligned<Vector<byte>>(ref dst);
                var kVec = Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.Add(ref keyRef, keyOffset));
                Unsafe.WriteUnaligned(ref dst, dVec ^ kVec);
                pos += vecSize;
                keyOffset += vecSize;
            }

            while (pos < length)
            {
                Unsafe.Add(ref dataRef, pos) ^= Unsafe.Add(ref keyRef, keyOffset++);
                pos++;
            }
        }
        else
        {
            while (length - pos >= 256)
            {
                for (var u = 0; u < 256; u += 8)
                {
                    ref byte dst = ref Unsafe.Add(ref dataRef, pos + u);
                    var dVal = Unsafe.ReadUnaligned<ulong>(ref dst);
                    var kVal = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref keyRef, u));
                    Unsafe.WriteUnaligned(ref dst, dVal ^ kVal);
                }

                pos += 256;
            }

            var keyOffset = 0;
            while (length - pos >= 8)
            {
                ref byte dst = ref Unsafe.Add(ref dataRef, pos);
                var dVal = Unsafe.ReadUnaligned<ulong>(ref dst);
                var kVal = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref keyRef, keyOffset));
                Unsafe.WriteUnaligned(ref dst, dVal ^ kVal);
                pos += 8;
                keyOffset += 8;
            }

            while (pos < length)
            {
                Unsafe.Add(ref dataRef, pos) ^= Unsafe.Add(ref keyRef, keyOffset++);
                pos++;
            }
        }
    }

    public static void XorInPlace(Span<byte> data, byte mask)
    {
        var pos = 0;
        var length = data.Length;
        ref byte dataRef = ref MemoryMarshal.GetReference(data);

        if (Vector.IsHardwareAccelerated)
        {
            var vecSize = Vector<byte>.Count;
            var maskVec = new Vector<byte>(mask);
            while (length - pos >= vecSize)
            {
                ref byte dst = ref Unsafe.Add(ref dataRef, pos);
                var v = Unsafe.ReadUnaligned<Vector<byte>>(ref dst);
                Unsafe.WriteUnaligned(ref dst, v ^ maskVec);
                pos += vecSize;
            }
        }

        while (pos < length)
        {
            Unsafe.Add(ref dataRef, pos) ^= mask;
            pos++;
        }
    }
}
