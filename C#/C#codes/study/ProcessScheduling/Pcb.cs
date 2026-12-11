using System;

namespace ProcessScheduling;

/// <summary>
/// 进程状态。三种:就绪 W(wait)、运行 R(run)、完成 F(finish)。
/// </summary>
internal enum ProcessState
{
    /// <summary>就绪(W):在就绪链里等待 CPU。</summary>
    Ready,

    /// <summary>运行(R):正占用 CPU。</summary>
    Running,

    /// <summary>完成(F):所需时间片已跑完,挂在完成链上。</summary>
    Finished,
}

/// <summary>
/// 进程控制块(PCB)。六个字段对应实验要求表 1.1:
/// 进程标识数、链指针、优先数/轮转时间片数、占用 CPU 时间片数、进程所需时间片数、进程状态。
/// </summary>
internal sealed class Pcb
{
    /// <summary>进程标识数(从 1 开始,固定不变)。</summary>
    public int Id { get; init; }

    /// <summary>链指针:同一条链上下一个进程的 ID;<c>0</c> 表示链尾。</summary>
    public int Next { get; set; }

    /// <summary>
    /// 优先数(优先数法)/ 轮转时间片数(简单轮转法)。
    /// 两种算法复用同一个字段,对应表 1.1 里"优先数/轮转时间片数"那一项。
    /// </summary>
    public int Priority { get; set; }

    /// <summary>占用 CPU 时间片数。优先数法下恒为 0,只有轮转法才累加。</summary>
    public int CpuTime { get; set; }

    /// <summary>剩余所需时间片数。每过一个时间片减 1,减到 0 即进程完成。</summary>
    public int AllTime { get; set; }

    /// <summary>进程状态。</summary>
    public ProcessState State { get; set; }

    /// <summary>状态对应的显示字符:W / R / F。用 switch 表达式而不是 if 链。</summary>
    public char StateChar => State switch
    {
        ProcessState.Ready => 'W',
        ProcessState.Running => 'R',
        _ => 'F',
    };
}
