using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using CommandLine;
using Mosfet.NeteaseMusic.Chain;
using Mosfet.NeteaseMusic.Entities;
using Mosfet.NeteaseMusic.Utils;

namespace Mosfet.NeteaseMusic;

public class NeteaseMusic
{
    private const int ReadBufferSize = 128 * 1024;
    private const int InitialPictureBufferSize = 1024 * 1024;
    private const int Rc4KeyBufferSize = 1024;
    private static readonly object ConsoleLock = new();

    private sealed class WorkerState
    {
        public readonly HeaderHandler Chain = AssembleChain();
        public readonly byte[] Rc4KeyBuffer = new byte[Rc4KeyBufferSize];
        public readonly byte[] PictureBuffer = GC.AllocateUninitializedArray<byte>(InitialPictureBufferSize);
        public readonly byte[] WorkBuffer = GC.AllocateUninitializedArray<byte>(256 * 1024);
        public readonly RC4 Rc4 = new();
        public byte[]? AudioBuffer;
    }

    public static void Main(string[] args)
    {
        var p = new Options();
        Parser.Default.ParseArguments<Options>(args)
            .WithParsed(o =>
            {
                p.Input = o.Input;
                p.Output = o.Output;
                var maxThreads = (short)Math.Max(Environment.ProcessorCount * 2, 16);
                p.ThreadNum = o.ThreadNum > 0 ? Math.Min(o.ThreadNum, maxThreads) : (short)1;
            });

        if (string.IsNullOrEmpty(p.Input)) return;
        var neteaseMusic = new NeteaseMusic();
        neteaseMusic.Run(p);
    }

    private void Run(Options options)
    {
        Console.WriteLine($"Path：{options.Input}。Thread Num：{options.ThreadNum}");

        var fileInfoList = FileUtils.ReadFileList(options.Input!, [".ncm"]);
        if (fileInfoList.Count == 0)
        {
            Console.WriteLine("当前目录下没有找到ncm文件!");
            return;
        }

        var outputDir = !string.IsNullOrWhiteSpace(options.Output)
            ? options.Output
            : Path.Combine(fileInfoList[0].Directory?.Parent?.FullName ?? fileInfoList[0].DirectoryName!, "convert");

        if (!Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }
        else
        {
            var convertedFileNameSet = FileUtils.ReadFileNamesWithoutExtension(outputDir, [".flac", ".mp3"]);
            if (convertedFileNameSet.Count != 0)
            {
                fileInfoList.RemoveAll(file =>
                    convertedFileNameSet.Contains(Path.GetFileNameWithoutExtension(file.Name)));
            }
        }

        if (fileInfoList.Count == 0)
        {
            Console.WriteLine("暂无需要转换的歌曲.");
            return;
        }

        // 按文件大小降序排列，配合动态队列实现 LPT 负载均衡，消除长尾等待
        fileInfoList.Sort((a, b) => b.Length.CompareTo(a.Length));

        Console.WriteLine($"找到 {fileInfoList.Count} 首歌曲.");

        var stopWatch = Stopwatch.StartNew();

        if (options.ThreadNum > 1 && fileInfoList.Count > 1)
        {
            var degree = Math.Min(options.ThreadNum, fileInfoList.Count);
            var partitioner = Partitioner.Create(fileInfoList, EnumerablePartitionerOptions.NoBuffering);
            Parallel.ForEach(
                partitioner,
                new ParallelOptions { MaxDegreeOfParallelism = degree },
                () => new WorkerState(),
                (fileInfo, _, state) =>
                {
                    ProcessSingleFile(fileInfo, outputDir, state);
                    return state;
                },
                _ => { });
        }
        else
        {
            var state = new WorkerState();
            foreach (var fileInfo in fileInfoList)
            {
                ProcessSingleFile(fileInfo, outputDir, state);
            }
        }

        stopWatch.Stop();

        Console.WriteLine($"已完成！用时 {stopWatch.Elapsed:hh\\:mm\\:ss\\:fffff}");
    }

    private static void ProcessSingleFile(FileInfo fileInfo, string outputDir, WorkerState state)
    {
        var ncmObject = new NcmObject
        {
            FileName = fileInfo.Name,
            OutputDirectory = outputDir,
            WorkBuffer = state.WorkBuffer,
            AudioBuffer = state.AudioBuffer,
            Rc4 = state.Rc4
        };

        try
        {
            using (var fs = new FileStream(fileInfo.FullName, FileMode.Open, FileAccess.Read, FileShare.Read,
                       ReadBufferSize, FileOptions.SequentialScan))
            {
                state.Chain.Handle(fileInfo, fs, state.Rc4KeyBuffer, state.PictureBuffer, ncmObject);
            }

            state.AudioBuffer = ncmObject.AudioBuffer;
            Console.WriteLine(ncmObject.ToString());
        }
        catch (Exception e)
        {
            lock (ConsoleLock)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"FileName: {ncmObject.FileName}\n Error: {e}");
                Console.ResetColor();
            }
        }
        finally
        {
            if (ncmObject.RentedPictureBuffer is not null)
            {
                ArrayPool<byte>.Shared.Return(ncmObject.RentedPictureBuffer);
                ncmObject.RentedPictureBuffer = null;
            }
        }
    }

    private static HeaderHandler AssembleChain()
    {
        var headerHandler = new HeaderHandler();
        headerHandler.SetNext(new Skip2Handler())
            .SetNext(new Rc4KeyLengthHandler())
            .SetNext(new Rc4KeyHandler())
            .SetNext(new MetaLengthHandler())
            .SetNext(new MetaContentHandler())
            .SetNext(new CrcHandler())
            .SetNext(new Skip5Handler())
            .SetNext(new AlbumImageLengthHandler())
            .SetNext(new AlbumImageHandler())
            .SetNext(new MusicDataHandler());

        return headerHandler;
    }
}
