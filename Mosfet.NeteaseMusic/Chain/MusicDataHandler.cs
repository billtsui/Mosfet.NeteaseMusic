using ATL;
using Mosfet.NeteaseMusic.Entities;
using Mosfet.NeteaseMusic.Utils;

namespace Mosfet.NeteaseMusic.Chain;

public class MusicDataHandler : AbstractHandler
{
    public override void Handle(FileInfo file, FileStream fs, byte[] rc4KeyDataArray, byte[] pictureDataArray,
        NcmObject ncmObject)
    {
        var rc4 = new RC4();
        rc4.KSA(rc4KeyDataArray[0..ncmObject.Rc4KeyLength]);
        var buffer = new byte[32 * 1024];

        int offset = 0;
        int sum = 0;

        var baseDir = file.Directory?.Parent?.FullName ?? file.DirectoryName!;
        var outputDir = Path.Combine(baseDir, "convert");
        var fileName = $"{Path.GetFileNameWithoutExtension(file.Name)}.{ncmObject.NeteaseCopyrightData!.Format}";
        var newFile = Path.Combine(outputDir, fileName);

        using (var stream = new FileStream(newFile, FileMode.Create, FileAccess.Write))
        {
            for (int len; (len = fs.Read(buffer)) > 0;)
            {
                rc4.PRGA(buffer, len);
                stream.Write(buffer, 0, len);
                offset += len;
                sum += len;
            }
        }

        if (ncmObject.AlbumImageLength > 0)
        {
            var track = new Track(newFile);
            track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(pictureDataArray.AsSpan(0, ncmObject.AlbumImageLength).ToArray()));
            track.Save();
        }


        ncmObject.MusicDataArrayLength = sum;
        //兼容file signatures是mp3但后缀是flac的歌曲
        // if (BitConverter.ToString(musicDataArray[0..3])
        //     .Equals("49-44-33"))
        //     ncmObject.NeteaseCopyrightData.Format = "mp3";

        base.Handle(file, fs, rc4KeyDataArray, pictureDataArray, ncmObject);
    }
}