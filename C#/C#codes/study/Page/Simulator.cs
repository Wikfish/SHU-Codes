using System;

namespace Page;

/// <summary>一次模拟跑完之后的统计结果。</summary>
internal sealed class SimulationResult
{
    public SimulationResult(string name, int frameCount, int totalAccesses, int pageFaults)
    {
        Name = name;
        FrameCount = frameCount;
        TotalAccesses = totalAccesses;
        PageFaults = pageFaults;
    }

    public string Name { get; }

    public int FrameCount { get; }

    public int TotalAccesses { get; }

    public int PageFaults { get; }

    /// <summary>缺页率,百分比。序列为空时按 0 处理,避免除零。</summary>
    public double FaultRate => TotalAccesses == 0 ? 0 : 100.0 * PageFaults / TotalAccesses;
}

/// <summary>
/// 通用的模拟循环:逐次访问、打印内存状态、统计缺页、输出统计行。
/// 四个算法都走这一套,所以过程输出格式天然一致。
/// </summary>
internal static class Simulator
{
    public static SimulationResult Run(IPageAlgorithm algorithm, int[] pages, int frameCount, OutputSink sink)
    {
        sink.Line();
        sink.Line($"===== {algorithm.Name} Page Replacement Algorithm =====");

        int faults = 0;

        for (int i = 0; i < pages.Length; i++)
        {
            bool fault = algorithm.Access(i);

            if (fault)
            {
                faults++;
            }

            string verdict = fault ? "Page fault" : "No page fault";
            sink.Line($"Access page {pages[i]}: Memory[{algorithm.MemoryText()}], {verdict}");
        }

        double rate = pages.Length == 0 ? 0 : 100.0 * faults / pages.Length;

        sink.Line($"{algorithm.Name} Algorithm Statistics: " +
                  $"Total accesses={pages.Length}, Page faults={faults}, Fault rate={rate:F2}%");

        return new SimulationResult(algorithm.Name, frameCount, pages.Length, faults);
    }
}
