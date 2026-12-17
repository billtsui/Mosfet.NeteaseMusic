using System.Buffers;
using Mosfet.NeteaseMusic.Entities;

namespace Mosfet.NeteaseMusic.Chain;

public class AlbumImageHandler : AbstractHandler
{
    public override void Handle(FileInfo file, FileStream fs, byte[] rc4KeyDataArray, byte[] pictureDataArray, NcmObject ncmObject)
    {
        var imageLength = ncmObject.AlbumImageLength;
        if (imageLength > 0)
        {
            byte[] targetBuffer;
            if (imageLength <= pictureDataArray.Length)
            {
                targetBuffer = pictureDataArray;
            }
            else
            {
                targetBuffer = ArrayPool<byte>.Shared.Rent(imageLength);
                ncmObject.RentedPictureBuffer = targetBuffer;
            }

            fs.ReadExactly(targetBuffer.AsSpan(0, imageLength));
        }

        base.Handle(file, fs, rc4KeyDataArray, pictureDataArray, ncmObject);
    }
}
