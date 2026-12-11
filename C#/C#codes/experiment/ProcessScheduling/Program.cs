using System;

namespace ProcessScheduling;

internal static class Program
{
    private const int ProcessCount = 5;

    // 优先数 0~100。最早给的是 0~40,但每片要掉 3,前两名挨得近的时候
    // 就会一个时间片换一次人,根本看不出优先数法该有的样子,所以把范围拉大了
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

        // 命令行随便给个整数就当随机种子,方便复现同一组进程;不给就用默认的
        Random random = ReadSeed(args) is int seed ? new Random(seed) : new Random();

        Pcb[] processes = CreateProcesses(random, algorithm.Value);
        var scheduler = new Scheduler(processes, algorithm.Value);
        var printer = new Printer();

        printer.PrintHead(algorithm == Algorithm.Priority ? "PRIORITY" : "ROUND ROBIN");

        scheduler.DispatchFirst();
        printer.PrintFrame(scheduler);      // 还没走时间片,先把初始状态打一帧

        while (true)
        {
            bool stillRunning = scheduler.Tick();
            printer.PrintFrame(scheduler);

            // 最后一帧(全部 F)也得打出来,所以是先打印后判断退出
            if (!stillRunning)
            {
                break;
            }
        }

        printer.PrintFinish();
        return 0;
    }

    // 大小写和前后空格都不管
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

    // 参数里只要有哪个能解析成整数,就拿来当种子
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

    private static Pcb[] CreateProcesses(Random random, Algorithm algorithm)
    {
        var processes = new Pcb[ProcessCount];

        for (int index = 0; index < ProcessCount; index++)
        {
            int id = index + 1;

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
