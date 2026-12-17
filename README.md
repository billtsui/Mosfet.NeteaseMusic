# Mosfet.NeteaseMusic

[![.NET](https://github.com/billtsui/Mosfet.NeteaseMusic/actions/workflows/dotnet.yml/badge.svg)](https://github.com/billtsui/Mosfet.NeteaseMusic/actions/workflows/dotnet.yml) ![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg) ![.NET Version](https://img.shields.io/badge/.NET-8.0-%23512bd4.svg?&logoColor=white) ![Windows 11](https://custom-icon-badges.demolab.com/badge/Windows_11_26H2-0078D6?logo=windows11) ![macOS 15](https://img.shields.io/badge/macOS_12.7.6-%231F161F?logo=apple&logoColor=fff) ![Pop!_OS 24.04](https://img.shields.io/badge/Pop!__OS_24.04-48B9C7?logo=popos&logoColor=fff)

<div align="center">
  <a href="#-english">English</a> | <a href="#-简体中文">简体中文</a>
</div>

---

## US English

A high-performance .NET 8 CLI tool that converts NetEase Cloud Music `.ncm` files to `.flac` / `.mp3` and embeds album cover artwork.

### Features & Architecture
- **SIMD-Accelerated Decryption**: Precomputes the 256-byte periodic RC4 keystream and decrypts audio payloads using `Vector<byte>` SIMD instructions (falling back to 64-bit `ulong` blocks), with `[ThreadStatic]` cached `Aes` ECB instances.
- **Single-Pass Disk I/O**:
  - **FLAC**: Injects `METADATA_BLOCK_PICTURE` directly into the decrypted FLAC stream in a single sequential pass, avoiding full-file re-reads and rewrites.
  - **MP3 & Other Formats**: Embeds cover artwork via an in-memory stream (`<= 64 MB`) using `z440.atl.core` before writing once to disk (falling back to file-based tagging for larger files).
- **Low-Allocation Pipeline**: Uses `stackalloc`, `ArrayPool<byte>.Shared` (supports covers of any size), in-place UTF-8 Base64 decoding, and `System.Text.Json` source generation, backed by .NET Server GC.
- **Dynamic Multi-Thread Scheduling**: Sorts pending files by size descending and dispatches them through an unbuffered `Partitioner` (`Parallel.ForEach`) to minimize tail latency.
- **Incremental Deduplication**: Automatically skips `.ncm` files if a matching `.flac` or `.mp3` file with the same base name already exists in the output directory.

### Build

Requires [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet build -c Release
```

### Usage

```bash
Mosfet.NeteaseMusic -p <input_directory> [-o <output_directory>] [-t <thread_number>]
```

For example:

```bash
Mosfet.NeteaseMusic -p D:\Music\ncm -o D:\Music\output -t 4
```

Or run directly with `dotnet`:

```bash
dotnet run --project Mosfet.NeteaseMusic -c Release -- -p D:\Music\ncm -t 4
```

#### Options
- **`-p`, `--Input`** (required): Directory containing `.ncm` files (case-insensitive extension matching).
- **`-o`, `--Output`** (optional): Output directory for converted audio files. Defaults to a `convert` folder alongside the input directory (i.e. `<parent_of_input>/convert`, or `<input>/convert` if the input directory has no parent).
- **`-t`, `--ThreadNumber`** (optional): Number of worker threads. Default is `1`; any positive integer up to `max(ProcessorCount * 2, 16)` is supported and takes effect whenever more than 1 file needs conversion.

---

## 🇨🇳 简体中文

一个基于 .NET 8 的高性能命令行工具，用于将网易云音乐 `.ncm` 文件解密转换为 `.flac` / `.mp3` 并内嵌专辑封面。

### 特性与优化说明
- **SIMD 向量化解密**：预生成 256 字节周期 RC4 密钥流表并使用 `Vector<byte>` SIMD 指令（不支持时回退 `ulong` 64 位块）批量异或解密，同时通过 `[ThreadStatic]` 复用 `Aes` ECB 实例。
- **单遍顺序写盘**：
  - **FLAC**：在流式解密阶段直接写入标准 `METADATA_BLOCK_PICTURE` 元数据块，一次顺序写盘完成，无需先落盘再整文件重写。
  - **MP3 等格式**：对于 `<= 64 MB` 的文件先在复用内存缓冲中完成解密并通过 `z440.atl.core` 写入封面后一次落盘（更大文件自动回退流式写入后加标签）。
- **低内存分配**：使用 `stackalloc`、`ArrayPool<byte>.Shared`（支持任意大小封面）、就地 UTF-8 Base64 解码以及 `System.Text.Json` 源生成器，并启用服务端 GC（`ServerGarbageCollection`）。
- **动态负载均衡**：按文件大小降序排列，使用无缓冲 `Partitioner` + `Parallel.ForEach` 动态领取任务，避免静态分桶导致的长尾等待。
- **断点续传 / 增量跳过**：自动检查输出目录中已存在的同名 `.flac` / `.mp3` 文件并跳过重复转换。

### 编译

需要安装 [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```bash
dotnet build -c Release
```

### 使用方法

```bash
Mosfet.NeteaseMusic -p <ncm目录> [-o <输出目录>] [-t <线程数>]
```

例如：

```bash
Mosfet.NeteaseMusic -p D:\Music\ncm -o D:\Music\output -t 4
```

也可以直接通过 `dotnet` 运行：

```bash
dotnet run --project Mosfet.NeteaseMusic -c Release -- -p D:\Music\ncm -t 4
```

#### 参数说明
- **`-p`, `--Input`**（必填）：指定包含 `.ncm` 文件的目录（扩展名匹配不区分大小写）。
- **`-o`, `--Output`**（可选）：指定输出目录。未指定时默认在输入目录的同级目录下创建 `convert` 文件夹（若输入目录为根目录等无父目录路径，则在输入目录下创建 `convert`）。
- **`-t`, `--ThreadNumber`**（可选）：转换线程数，默认为 `1`；支持大于 0 的任意正整数（上限为 `max(CPU核心数 * 2, 16)`），当待转换歌曲超过 1 首且线程数大于 1 时自动启用多线程并发。
