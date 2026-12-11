using System;
using System.Collections.Generic;
using System.Text;

namespace ProcessScheduling;

/// <summary>
/// 输出格式化:每个时间片打印一帧,格式与实验要求给出的示例一致。
///
/// 一帧长这样:
///   ============================
///   RUNNING PROC. WAITING QUEUE
///   2             3 4 1 5
///   ============================
///   ID       1  2  3  4  5
///   PRIORITY 9 38 30 29  0
///   CPUTIME  0  0  0  0  0
///   ALLTIME  3  3  6  3  4
///   STATE    W  R  W  W  W
///   NEXT     5  3  4  1  0
///
/// 表格是"转置"的:每一行是一个字段,每一列是一个进程,列按 ID 升序排列。
/// 帧与帧之间靠开头那条分隔线隔开,所以帧尾不再重复打印分隔线。
/// </summary>
internal sealed class Printer
{
    public const string Separator = "============================";

    private const int LabelWidth = 10;            // 字段名列宽
    private const int ValueWidth = 3;             // 每个数值列宽
    private const int RunningColumnWidth = 14;    // "RUNNING PROC." 那一列的宽度

    /// <summary>打印算法标题,例如 OUTPUT OF PRIORITY。</summary>
    public void PrintHead(string algorithmName)
        => Console.WriteLine($"OUTPUT OF {algorithmName}");

    /// <summary>打印一帧完整的进程状态表。</summary>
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

        // builder 末尾已经有换行(AppendRow 用的是 AppendLine),所以这里用 Write 而不是 WriteLine
        Console.Write(builder.ToString());
    }

    /// <summary>打印结束线,再打印 SYSTEM FINISHED。</summary>
    public void PrintFinish()
    {
        Console.WriteLine(Separator);
        Console.WriteLine("SYSTEM FINISHED");
    }

    /// <summary>"RUNNING PROC." 与 "WAITING QUEUE" 那一行;没有进程时该列留空。</summary>
    private static string BuildRunningAndQueueLine(Scheduler scheduler)
    {
        string running = scheduler.RunId == 0 ? string.Empty : scheduler.RunId.ToString();
        string waiting = string.Join(" ", scheduler.ReadyChain());

        return running.PadRight(RunningColumnWidth) + waiting;
    }

    /// <summary>追加一行:字段名 + 各进程对应字段的值。</summary>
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
