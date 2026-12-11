using System;
using System.IO;

namespace FileSystemSim;

internal static class Program
{
    public static int Main(string[] args)
    {
        string allocName = "bitmap";
        string? scriptPath = null;

        foreach (string arg in args)
        {
            if (arg.StartsWith("--alloc=", StringComparison.OrdinalIgnoreCase))
            {
                allocName = arg["--alloc=".Length..];
            }
            else
            {
                scriptPath = arg;
            }
        }

        IBlockAllocator? allocator = allocName.ToLowerInvariant() switch
        {
            "bitmap" => new BitmapAllocator(),
            "chain" => new ChainAllocator(),
            _ => null,
        };

        if (allocator is null)
        {
            Console.Error.WriteLine($"未知的空间管理方式:{allocName}(只支持 bitmap 或 chain)");
            return 2;
        }

        string[]? script = null;

        if (scriptPath is not null)
        {
            if (!File.Exists(scriptPath))
            {
                Console.Error.WriteLine($"找不到脚本文件:{scriptPath}");
                return 2;
            }

            script = File.ReadAllLines(scriptPath);
        }

        var disk = new Disk();
        var fileSystem = new FileSystem(disk, allocator);
        var loop = new CommandLoop(fileSystem);

        Console.WriteLine($"空间管理:{allocator.Name}   磁盘:{Disk.TotalBlocks} 块 × {Disk.BlockSize} 字节   " +
                          $"空闲 {allocator.FreeCount} 块");
        Console.WriteLine();

        if (script is null)
        {
            loop.RunInteractive();
        }
        else
        {
            loop.RunScript(script);
        }

        return 0;
    }
}
