using CommandLine;
namespace Mosfet.NeteaseMusic.Entities;

public class Options
{
    [Option('p', "Input", Required = true, HelpText = "网易云音乐下载目录")]
    public string? Input { get; set; }

    [Option('o', "Output", HelpText = "输出目录")]
    public string? Output { get; set; }

    [Option('t', "ThreadNumber", HelpText = "转换线程数，默认1")]
    public short ThreadNum { get; set; } = 1;
}
