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
    private const int MaxNameCols = 48;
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
        new NeteaseMusic().Run(p);
    }

    private void Run(Options options)
    {
        var fileInfoList = FileUtils.ReadFileList(options.Input!, [".ncm"]);
        if (fileInfoList.Count == 0)
        {
            Console.WriteLine($"输入目录: {options.Input}\n当前目录下没有找到 ncm 文件!");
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
            var converted = FileUtils.ReadFileNamesWithoutExtension(outputDir, [".flac", ".mp3"]);
            if (converted.Count != 0)
                fileInfoList.RemoveAll(f => converted.Contains(Path.GetFileNameWithoutExtension(f.Name)));
        }

        Console.WriteLine($"输入目录: {options.Input}\n输出目录: {outputDir}");
        if (fileInfoList.Count == 0)
        {
            Console.WriteLine("暂无需要转换的歌曲.");
            return;
        }

        // 按文件大小降序排列，配合动态队列实现 LPT 负载均衡，消除长尾等待
        fileInfoList.Sort((a, b) => b.Length.CompareTo(a.Length));

        var total = fileInfoList.Count;
        var effectiveThreads = total > 1 ? Math.Min(options.ThreadNum, total) : 1;
        var digits = total.ToString().Length;
        var progWidth = Math.Max(digits * 2 + 3, 6);
        var sep = new string('-', progWidth + 28 + MaxNameCols);
        int completed = 0, failed = 0;

        Console.WriteLine($"并发线程: {effectiveThreads} | 待转换: {total} 首\n");
        Console.WriteLine($"{"进度" + new string(' ', progWidth - 4)}  格式      音频      封面  歌曲\n{sep}");

        var stopWatch = Stopwatch.StartNew();

        void Process(FileInfo fileInfo, WorkerState state)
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
                PrintRow(ref completed, total, digits, progWidth,
                    (ncmObject.NeteaseCopyrightData?.Format ?? "?").ToUpperInvariant(),
                    NcmObject.FormatSize(ncmObject.MusicDataArrayLength),
                    NcmObject.FormatSize(ncmObject.AlbumImageLength),
                    Path.GetFileNameWithoutExtension(fileInfo.Name.AsSpan()));
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref failed);
                PrintRow(ref completed, total, digits, progWidth, "FAIL", "-", "-",
                    $"{Path.GetFileNameWithoutExtension(fileInfo.Name.AsSpan())} ({e.Message})", isError: true);
            }
            finally
            {
                if (ncmObject.RentedPictureBuffer is not null)
                    ArrayPool<byte>.Shared.Return(ncmObject.RentedPictureBuffer);
            }
        }

        if (effectiveThreads > 1)
        {
            Parallel.ForEach(
                Partitioner.Create(fileInfoList, EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = effectiveThreads },
                () => new WorkerState(),
                (fileInfo, _, state) => { Process(fileInfo, state); return state; },
                _ => { });
        }
        else
        {
            var state = new WorkerState();
            foreach (var fileInfo in fileInfoList) Process(fileInfo, state);
        }

        stopWatch.Stop();
        Console.WriteLine(sep);
        Console.WriteLine(failed == 0
            ? $"完成: 共 {total} 首，用时 {stopWatch.Elapsed:hh\\:mm\\:ss\\.ff}"
            : $"完成: 成功 {total - failed} 首，失败 {failed} 首，用时 {stopWatch.Elapsed:hh\\:mm\\:ss\\.ff}");
    }

    private static void PrintRow(ref int completed, int total, int digits, int progWidth,
        string tag, string audio, string cover, ReadOnlySpan<char> name, bool isError = false)
    {
        var suffix = $"  {tag,-4}  {audio,8}  {cover,8}  {Truncate(name, MaxNameCols)}";
        lock (ConsoleLock)
        {
            var prog = $"[{(++completed).ToString().PadLeft(digits)}/{total}]".PadRight(progWidth);
            if (isError) Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(prog + suffix);
            if (isError) Console.ResetColor();
        }
    }

    private static string Truncate(ReadOnlySpan<char> text, int maxCols)
    {
        int width = 0, cutIdx = -1;
        for (var i = 0; i < text.Length; i++)
        {
            var cw = text[i] is (>= '\u1100' and <= '\u115F') or (>= '\u2E80' and <= '\uA4CF')
                or (>= '\uAC00' and <= '\uD7A3') or (>= '\uF900' and <= '\uFAFF')
                or (>= '\uFE10' and <= '\uFE6F') or (>= '\uFF01' and <= '\uFF60') or (>= '\uFFE0' and <= '\uFFE6') ? 2 : 1;
            if (width + cw <= maxCols - 3) cutIdx = i + 1;
            if ((width += cw) > maxCols) return string.Concat(text[..Math.Max(cutIdx, 0)], "...");
        }
        return text.ToString();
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
