using System;

namespace ProcessScheduling;

/// <summary>
/// 入口:读入调度算法、随机生成进程、驱动调度循环、打印每一帧。
/// </summary>
internal static class Program
{
    private const int ProcessCount = 5;

    // 伪随机数的取值范围(闭区间,由 Random.Next 的用法保证)
    private const int PriorityMin = 0;
    private const int PriorityMax = 100;
    private const int AllTimeMin = 2;
    private const int AllTimeMax = 10;
    private const int QuantumMin = 2;      // 轮转时间片数
    private const int QuantumMax = 4;

    public static int Main(string[] args)
    {
        Console.Write("TYPE THE ALGORITHM:");

        Algorithm? algorithm = ParseAlgorithm(Console.ReadLine());
        if (algorithm is null)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine("未知的算法。请输入 priority 或 round robin。");
            return 2;
        }

        // 命令行给一个整数就当作随机种子,便于复现;不给就是默认的随机种子
        Random random = ReadSeed(args) is int seed ? new Random(seed) : new Random();

        Pcb[] processes = CreateProcesses(random, algorithm.Value);
        var scheduler = new Scheduler(processes, algorithm.Value);
        var printer = new Printer();

        printer.PrintHead(algorithm == Algorithm.Priority ? "PRIORITY" : "ROUND ROBIN");

        scheduler.DispatchFirst();          // 链首进程投入运行
        printer.PrintFrame(scheduler);      // 调度开始前的那一帧

        while (true)
        {
            bool stillRunning = scheduler.Tick();   // 推进一个时间片
            printer.PrintFrame(scheduler);          // 打印推进后的状态

            if (!stillRunning)
            {
                break;                              // 就绪链空且无运行进程 → 全部完成
            }
        }

        printer.PrintFinish();
        return 0;
    }

    /// <summary>解析算法名,大小写和空格都不敏感。</summary>
    private static Algorithm? ParseAlgorithm(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        string key = input.Trim().ToLowerInvariant();

        return key switch
        {
            "priority" => Algorithm.Priority,
            "round robin" => Algorithm.RoundRobin,
            "roundrobin" => Algorithm.RoundRobin,
            "rr" => Algorithm.RoundRobin,
            _ => null,
        };
    }

    /// <summary>从命令行参数里找随机种子;没有则返回 null。</summary>
    private static int? ReadSeed(string[] args)
    {
        foreach (string arg in args)
        {
            if (int.TryParse(arg, out int seed))
            {
                return seed;
            }
        }

        return null;
    }

    /// <summary>随机生成 5 个进程,初始状态全部为就绪 W。</summary>
    private static Pcb[] CreateProcesses(Random random, Algorithm algorithm)
    {
        var processes = new Pcb[ProcessCount];

        for (int index = 0; index < ProcessCount; index++)
        {
            int id = index + 1;

            // 优先数法用"优先数",轮转法用"轮转时间片数",都填进同一个字段
            int priorityOrQuantum = algorithm == Algorithm.Priority
                ? random.Next(PriorityMin, PriorityMax + 1)
                : random.Next(QuantumMin, QuantumMax + 1);

            processes[index] = new Pcb
            {
                Id = id,
                Next = 0,
                Priority = priorityOrQuantum,
                CpuTime = 0,
                AllTime = random.Next(AllTimeMin, AllTimeMax + 1),
                State = ProcessState.Ready,
            };
        }

        return processes;
    }
}
