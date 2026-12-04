# Mosfet.NeteaseMusic

[![.NET](https://github.com/billtsui/Mosfet.NeteaseMusic/actions/workflows/dotnet.yml/badge.svg)](https://github.com/billtsui/Mosfet.NeteaseMusic/actions/workflows/dotnet.yml) ![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg) ![.NET Version](https://img.shields.io/badge/.NET-8.0.134-%23512bd4.svg?&logoColor=white) ![Windows 11](https://custom-icon-badges.demolab.com/badge/Windows_11_26H2-0078D6?logo=windows11) ![macOS 15](https://img.shields.io/badge/macOS_12.7.6-%231F161F?logo=apple&logoColor=fff" ) ![Pop!_OS 24.04](https://img.shields.io/badge/Pop!__OS_24.04-48B9C7?logo=popos&logoColor=fff)


<div align="center">
  <a href="#-english">English</a> | <a href="#-简体中文">简体中文</a>
</div>

---

## 🇺🇸 English
Welcome to this project.

This is a tool that converts .ncm files to .flac files.

## Usage
After successful compilation, navigate to the directory where the program is located from the command line and run the program using the following format:

```bash 
GoldenCudgel -p your_directory -t 4
```

For example:
```bash
GoldenCudgel -p D:\Music\ncm -t 4
```
---

> **-p**, required. Specify the directory where the .ncm files are located.

> **-t**, Number of threads: 1, 2, 4, or 8. The default value is 1. This parameter takes effect and enables multithreading mode when the number of songs exceeds 20. 

The program will create a folder named “convert” in the same directory as the .ncm directory, and the converted .flac files will be saved in that folder.

## 🇨🇳 简体中文
欢迎来到本项目。

这是一个可以将.ncm文件转换为.flac文件的工具。

## 使用方法
编译成功后，在命令行中进入到程序所在的目录，按照下面的格式运行程序：
```bash 
GoldenCudgel -p 你的目录 -t 4
```

例如
```bash
GoldenCudgel -p D:\Music\ncm -t 4
```

> **-p**, 必填。指定.ncm文件所在的目录。

> **-t**, 线程数，可选1、2、4、8。默认是1，当歌曲数量超过20首时，该参数生效并开启多线程模式。

程序会在.ncm目录所在的同级目录下创建一个名为"convert"的文件夹，转换后的.flac文件将保存在该文件夹中。
