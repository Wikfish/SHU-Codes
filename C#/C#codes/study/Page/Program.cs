using System;
using System.IO;

namespace Page;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("用法: dotnet run -- <输入文件> [输出文件]");
            Console.WriteLine("例:   dotnet run -- samples/sample3.txt result.txt");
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

        PageTrace trace;

        try
        {
            trace = InputParser.Parse(lines);
        }
        catch (InvalidDataException ex)
        {
            Console.Error.WriteLine($"输入文件内容不对:{ex.Message}");
            return 2;
        }

        PrintInput(sink, trace);

        var results = new SimulationResult[4];

        results[0] = Simulator.Run(new FifoAlgorithm(trace.Pages, trace.FrameCount), trace.Pages, trace.FrameCount, sink);
        results[1] = Simulator.Run(new LruAlgorithm(trace.Pages, trace.FrameCount), trace.Pages, trace.FrameCount, sink);
        results[2] = Simulator.Run(new ClockAlgorithm(trace.Pages, trace.FrameCount), trace.Pages, trace.FrameCount, sink);
        results[3] = Simulator.Run(new OptAlgorithm(trace.Pages, trace.FrameCount), trace.Pages, trace.FrameCount, sink);

        PrintComparison(sink, results);

        return 0;
    }

    private static void PrintInput(OutputSink sink, PageTrace trace)
    {
        sink.Line("INPUT:");

        string sequence = trace.Pages.Length == 0 ? "(empty)" : string.Join(" ", trace.Pages);
        sink.Line($"PAGE SEQUENCE: {sequence}");
        sink.Line($"FRAME COUNT: {trace.FrameCount}");
    }

    private static void PrintComparison(OutputSink sink, SimulationResult[] results)
    {
        sink.Line();
        sink.Line("===== PERFORMANCE COMPARISON =====");
        sink.Line($"{"ALGORITHM",-12}{"FRAMES",7}{"TOTAL",7}{"FAULTS",8}{"FAULT RATE",12}");

        foreach (SimulationResult result in results)
        {
            sink.Line($"{result.Name,-12}{result.FrameCount,7}{result.TotalAccesses,7}" +
                      $"{result.PageFaults,8}{result.FaultRate,11:F2}%");
        }
    }
}
