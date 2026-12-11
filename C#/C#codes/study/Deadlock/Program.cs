using System;
using System.Collections.Generic;
using System.IO;

namespace Deadlock;

internal static class Program
{
    /// <summary>实验设定:3 个进程共享 10 个系统资源。</summary>
    private const int ProcessCount = 3;
    private const int ResourceTotal = 10;

    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("用法: dotnet run -- <输入文件> [输出文件]");
            Console.WriteLine("例:   dotnet run -- samples/banker-prevent.txt result.txt");
            Console.WriteLine("      dotnet run -- samples/ordered.txt");
            return 2;
        }

        string inputPath = args[0];
        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"找不到输入文件:{inputPath}");
            return 2;
        }

        string? outputPath = args.Length > 1 ? args[1] : null;
        string[] lines = File.ReadAllLines(inputPath);

        using var sink = new OutputSink(outputPath);

        // 先把输入原样回显一遍,和指导书里的输出对得上
        sink.Line("INPUT:");
        foreach (string line in lines)
        {
            if (line.Trim().Length > 0)
            {
                sink.Line(line);
            }
        }

        return LooksLikeOrdered(lines)
            ? RunOrdered(sink, lines)
            : RunBanker(sink, lines);
    }

    private static bool LooksLikeOrdered(string[] lines)
    {
        foreach (string line in lines)
        {
            if (line.Contains("RESOURCE TOTALS", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>题一:银行家算法。</summary>
    private static int RunBanker(OutputSink sink, string[] lines)
    {
        int option = 0;
        var claims = new int[ProcessCount][];
        var maxClaim = new int[ProcessCount];

        foreach (string line in lines)
        {
            string upper = line.ToUpperInvariant();

            if (upper.StartsWith("OPTION", StringComparison.Ordinal))
            {
                option = InputLine.Single(line);
            }
            else if (upper.Contains("MAXCLAIM", StringComparison.Ordinal))
            {
                // 注意 MAXCLAIM 里也含 "CLAIM",所以这条要放在前面判断
                int process = InputLine.ProcessNumber(line);
                if (process >= 1 && process <= ProcessCount)
                {
                    maxClaim[process - 1] = InputLine.Single(line);
                }
            }
            else if (upper.Contains("CLAIM OF PROCESS", StringComparison.Ordinal))
            {
                int process = InputLine.ProcessNumber(line);
                if (process >= 1 && process <= ProcessCount)
                {
                    claims[process - 1] = InputLine.Ints(line);
                }
            }
        }

        for (int i = 0; i < ProcessCount; i++)
        {
            if (claims[i] is null || claims[i].Length == 0)
            {
                Console.Error.WriteLine($"输入里缺少进程 {i + 1} 的 CLAIM 序列");
                return 2;
            }
        }

        var simulator = new BankerSimulator(sink, claims, maxClaim, usePrevention: option == 0, resourceTotal: ResourceTotal);
        return simulator.Run() ? 0 : 1;
    }

    /// <summary>题二:有序资源使用法。</summary>
    private static int RunOrdered(OutputSink sink, string[] lines)
    {
        int[] totals = Array.Empty<int>();
        var claims = new List<(int ResourceClass, int Amount)>[ProcessCount];

        for (int i = 0; i < ProcessCount; i++)
        {
            claims[i] = new List<(int, int)>();
        }

        foreach (string line in lines)
        {
            string upper = line.ToUpperInvariant();

            if (upper.StartsWith("RESOURCE TOTALS", StringComparison.Ordinal))
            {
                totals = InputLine.Ints(line);
            }
            else if (upper.Contains("CLAIM OF PROCESS", StringComparison.Ordinal))
            {
                int process = InputLine.ProcessNumber(line);
                if (process >= 1 && process <= ProcessCount)
                {
                    claims[process - 1] = ParseOrderedClaims(line);
                }
            }
        }

        if (totals.Length == 0)
        {
            Console.Error.WriteLine("输入里缺少 RESOURCE TOTALS");
            return 2;
        }

        var simulator = new OrderedResourceSimulator(sink, totals, claims);
        return simulator.Run() ? 0 : 1;
    }

    /// <summary>解析 "1:2 2:1 3:1 0" 这种写法,0 单独出现表示终止。</summary>
    private static List<(int ResourceClass, int Amount)> ParseOrderedClaims(string line)
    {
        var result = new List<(int, int)>();

        int colon = line.IndexOf(':');
        string tail = colon < 0 ? line : line[(colon + 1)..];
        string[] tokens = tail.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (string token in tokens)
        {
            if (token == "0")
            {
                result.Add((0, 0));
                continue;
            }

            string[] pair = token.Split(':');
            if (pair.Length != 2)
            {
                continue;
            }

            result.Add((int.Parse(pair[0]), int.Parse(pair[1])));
        }

        return result;
    }
}
