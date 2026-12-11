using System;

namespace ProcessScheduling;

// W = 就绪,R = 运行,F = 完成
internal enum ProcessState
{
    Ready,
    Running,
    Finished,
}

// 进程控制块。字段照实验要求的表 1.1 来,一项没多一项没少
internal sealed class Pcb
{
    public int Id { get; init; }          // 进程标识数

    // 链指针。存的是下一个进程的 ID 而不是对象引用,0 当链尾。
    // 这样和教材图 1.1 那种"数组下标当指针"的画法能对得上
    public int Next { get; set; }

    // 优先数法装优先数,轮转法装轮转时间片数,两种算法共用这一个字段
    public int Priority { get; set; }

    // 占用 CPU 的时间片数。优先数法里用不上,一直是 0
    public int CpuTime { get; set; }

    // 还剩几个时间片没跑完。减到 0 就算完成
    public int AllTime { get; set; }

    public ProcessState State { get; set; }

    // 表格里 STATE 那行只放一个字母
    public char StateChar => State switch
    {
        ProcessState.Ready => 'W',
        ProcessState.Running => 'R',
        _ => 'F',
    };
}
