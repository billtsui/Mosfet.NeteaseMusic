using System.Buffers.Binary;
using Mosfet.NeteaseMusic.Entities;

namespace Mosfet.NeteaseMusic.Chain;

public class AlbumImageLengthHandler : AbstractHandler
{
    public override void Handle(FileInfo file, FileStream fs, byte[] rc4KeyDataArray, byte[] pictureDataArray, NcmObject ncmObject)
    {
        Span<byte> buffer = stackalloc byte[4];
        fs.ReadExactly(buffer);
        ncmObject.AlbumImageLength = BinaryPrimitives.ReadInt32LittleEndian(buffer);

        base.Handle(file, fs, rc4KeyDataArray, pictureDataArray, ncmObject);
    }
}
