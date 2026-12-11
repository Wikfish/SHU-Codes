using System;
using System.Collections.Generic;
using System.Text;

namespace ProcessScheduling;

// 打一帧状态表。表格是转置的 —— 一行一个字段,一列一个进程,
// 列固定按 ID 升序排,跟链表的实际次序无关(链的次序看上面 WAITING QUEUE 那行)。
internal sealed class Printer
{
    public const string Separator = "============================";

    private const int LabelWidth = 10;
    private const int ValueWidth = 3;
    private const int RunningColumnWidth = 14;   // "RUNNING PROC." 那一列的宽度

    public void PrintHead(string algorithmName)
        => Console.WriteLine($"OUTPUT OF {algorithmName}");

    public void PrintFrame(Scheduler scheduler)
    {
        var builder = new StringBuilder();

        builder.AppendLine(Separator);
        builder.AppendLine("RUNNING PROC. WAITING QUEUE");
        builder.AppendLine(BuildRunningAndQueueLine(scheduler));
        builder.AppendLine(Separator);

        IReadOnlyList<Pcb> processes = scheduler.Processes;

        AppendRow(builder, "ID", processes, p => p.Id.ToString());
        AppendRow(builder, "PRIORITY", processes, p => p.Priority.ToString());
        AppendRow(builder, "CPUTIME", processes, p => p.CpuTime.ToString());
        AppendRow(builder, "ALLTIME", processes, p => p.AllTime.ToString());
        AppendRow(builder, "STATE", processes, p => p.StateChar.ToString());
        AppendRow(builder, "NEXT", processes, p => p.Next.ToString());

        // AppendRow 已经写过换行了,这里再 WriteLine 每帧之间就会多一个空行
        Console.Write(builder.ToString());
    }

    public void PrintFinish()
    {
        Console.WriteLine(Separator);
        Console.WriteLine("SYSTEM FINISHED");
    }

    // 运行进程 + 就绪队列。没有的时候那列就空着
    private static string BuildRunningAndQueueLine(Scheduler scheduler)
    {
        string running = scheduler.RunId == 0 ? string.Empty : scheduler.RunId.ToString();
        string waiting = string.Join(" ", scheduler.ReadyChain());

        return running.PadRight(RunningColumnWidth) + waiting;
    }

    // 拼一行:先是字段名,后面跟每个进程的这个字段
    private static void AppendRow(
        StringBuilder builder,
        string label,
        IReadOnlyList<Pcb> processes,
        Func<Pcb, string> selector)
    {
        builder.Append(label.PadRight(LabelWidth));

        foreach (Pcb process in processes)
        {
            builder.Append(selector(process).PadLeft(ValueWidth));
        }

        builder.AppendLine();
    }
}
