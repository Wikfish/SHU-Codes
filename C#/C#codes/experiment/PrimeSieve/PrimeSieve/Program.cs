using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PrimeSieve;

/// <summary>
/// 入口。显式写 Main 而不是 top-level statements,是为了看清入口签名、
/// 参数数组和返回码 —— 这三样是控制台程序的基础。
/// </summary>
internal static class Program
{
    private const int DefaultLimit = 1_000_000;

    /// <summary>返回 0 表示成功,2 表示命令行参数有问题。</summary>
    public static int Main(string[] args)
    {
        if (!TryParseArguments(args, out int limit, out bool verbose, out string? error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine("用法: PrimeSieve [N] [-v]");
            Console.Error.WriteLine("  N        上界,筛选 ≤N 的素数,默认 1000000");
            Console.Error.WriteLine("  -v       逐层打印每一层的上界和素数个数");
            return 2;
        }

        // 方法组赋给委托变量:ReportLevel 的签名正好匹配 Action<LevelInfo>
        Action<LevelInfo>? onLevel = null;
        if (verbose)
        {
            onLevel = ReportLevel;
        }

        // 筛选和输出分开计时,否则分不清慢在算还是慢在打印
        var sieveTimer = Stopwatch.StartNew();
        List<int> primes = Primes.Sieve(limit, onLevel);
        sieveTimer.Stop();

        var outputTimer = Stopwatch.StartNew();
        WritePrimes(primes);
        outputTimer.Stop();

        // 诊断信息走 stderr,这样 stdout 重定向到文件时是干净的一列素数
        Console.Error.WriteLine($"N = {limit:N0}");
        Console.Error.WriteLine($"素数个数 π(N) = {primes.Count:N0}");
        Console.Error.WriteLine($"筛选耗时 = {sieveTimer.Elapsed.TotalMilliseconds:F1} ms");
        Console.Error.WriteLine($"输出耗时 = {outputTimer.Elapsed.TotalMilliseconds:F1} ms");

        return 0;
    }

    /// <summary>
    /// 解析命令行。<c>out</c> 参数让一个方法能同时返回「是否成功」和多个结果值。
    /// </summary>
    private static bool TryParseArguments(string[] args, out int limit, out bool verbose, out string? error)
    {
        limit = DefaultLimit;
        verbose = false;
        error = null;

        foreach (string arg in args)
        {
            switch (arg)
            {
                case "-v":
                case "--verbose":       // 多个 case 标签共用一段逻辑
                    verbose = true;
                    break;

                default:
                    if (!int.TryParse(arg, out int value))
                    {
                        error = $"无法识别的参数:{arg}";
                        return false;
                    }

                    if (value < 0)
                    {
                        error = $"N 不能为负数:{value}";
                        return false;
                    }

                    limit = value;
                    break;
            }
        }

        return true;
    }

    /// <summary>详细模式下的单层报告,写 stderr。</summary>
    private static void ReportLevel(LevelInfo info)
    {
        string source = info.FromBase
            ? $"硬编码 {string.Join(", ", Primes.BasePrimes)}"
            : $"{info.SievePrimeCount:N0} 个素数";

        Console.Error.WriteLine(
            $"[层 {info.Level}] 上界 {info.Bound:N0}  筛子: {source}  → 本层素数 {info.PrimeCount:N0} 个");
    }

    /// <summary>
    /// 输出到 stdout,一行一个。
    /// </summary>
    /// <remarks>
    /// 78,498 行如果每行调一次 Console.WriteLine,调用开销会很明显。
    /// 先拼进 StringBuilder,再一次性写出。
    /// </remarks>
    private static void WritePrimes(List<int> primes)
    {
        var builder = new StringBuilder(primes.Count * 8);
        foreach (int prime in primes)
        {
            builder.Append(prime).Append('\n');
        }

        Console.Out.Write(builder.ToString());
    }
}
