using System.Collections.Generic;

namespace ProcessScheduling;

/// <summary>调度算法。</summary>
internal enum Algorithm
{
    /// <summary>优先数法。</summary>
    Priority,

    /// <summary>简单轮转法。</summary>
    RoundRobin,
}

/// <summary>
/// 调度器:维护三条链,并实现两种调度算法的一个时间片推进。
///
/// 三条链:
///   · 运行 —— 用 <c>_runId</c> 表示单个进程,它【不在】就绪链里(见图 1.1)
///   · 就绪链 —— 单链表,用 _headId / _tailId 定位两端
///   · 完成链 —— 单链表,进程跑完后挂到这里
/// </summary>
internal sealed class Scheduler
{
    private readonly Pcb[] _pcbs;          // 下标 = Id - 1,便于按 ID 直接取

    private int _runId;                    // 0 = 没有进程在运行

    private int _readyHeadId;
    private int _readyTailId;

    private int _finishHeadId;
    private int _finishTailId;

    public Scheduler(Pcb[] pcbs, Algorithm algorithm)
    {
        _pcbs = pcbs;
        Algorithm = algorithm;
        BuildInitialChain();
    }

    public Algorithm Algorithm { get; }

    /// <summary>全部进程,按 ID 升序(输出表按这个顺序排列各列)。</summary>
    public IReadOnlyList<Pcb> Processes => _pcbs;

    /// <summary>当前运行进程的 ID;0 表示没有。</summary>
    public int RunId => _runId;

    /// <summary>按 ID 取 PCB。</summary>
    public Pcb Get(int id) => _pcbs[id - 1];

    /// <summary>就绪链的 ID 序列,从链首到链尾。</summary>
    public IEnumerable<int> ReadyChain()
    {
        int id = _readyHeadId;
        while (id != 0)
        {
            yield return id;               // 迭代器:按需产出,不预先建集合
            id = Get(id).Next;
        }
    }

    /// <summary>完成链的 ID 序列,从链首到链尾。</summary>
    public IEnumerable<int> FinishChain()
    {
        int id = _finishHeadId;
        while (id != 0)
        {
            yield return id;
            id = Get(id).Next;
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 建初始链
    // ─────────────────────────────────────────────────────────────

    private void BuildInitialChain()
    {
        if (Algorithm == Algorithm.Priority)
        {
            // 优先数法:按优先数从高到低
            for (int id = 1; id <= _pcbs.Length; id++)
            {
                InsertReadyByPriority(id);
            }
        }
        else
        {
            // 轮转法:按进入次序(这里就按 ID 顺序)
            for (int id = 1; id <= _pcbs.Length; id++)
            {
                AppendReady(id);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 调度:第一个进程 + 每过一个时间片推进一步
    // ─────────────────────────────────────────────────────────────

    /// <summary>把就绪链链首投入运行(调度开始的第一步)。</summary>
    public void DispatchFirst() => _runId = DispatchNext();

    /// <summary>
    /// 推进一个时间片,返回是否还有进程在跑(或还有就绪进程)。
    /// </summary>
    public bool Tick()
    {
        if (_runId == 0)
        {
            return false;
        }

        Pcb run = Get(_runId);

        // ① 时间片到
        run.AllTime--;

        if (Algorithm == Algorithm.Priority)
        {
            run.Priority -= 3;             // 一个时间片内没跑完,优先数降 3
        }
        else
        {
            run.CpuTime++;                 // 轮转法:累计本次已占用 CPU 的时间片
        }

        // ② 先判是否跑完
        if (run.AllTime <= 0)
        {
            run.State = ProcessState.Finished;
            MoveToFinish(run.Id);
            _runId = 0;
        }
        else if (Algorithm == Algorithm.Priority)
        {
            // ③ 优先数法:现行进程优先数不低于链首就继续,否则让出 CPU
            int headId = _readyHeadId;
            bool keepRunning = headId == 0 || run.Priority >= Get(headId).Priority;

            if (!keepRunning)
            {
                InsertReadyByPriority(run.Id);
                run.State = ProcessState.Ready;
                _runId = 0;
            }
        }
        else
        {
            // ③ 轮转法:本次占用时间等于轮转片数,就排到链尾
            if (run.CpuTime == run.Priority)
            {
                AppendReady(run.Id);
                run.State = ProcessState.Ready;
                _runId = 0;
            }
        }

        // ④ 没有运行进程了,就从链首取一个
        if (_runId == 0)
        {
            _runId = DispatchNext();
        }

        return _runId != 0;
    }

    /// <summary>从就绪链摘链首投入运行;链空则返回 0。</summary>
    private int DispatchNext()
    {
        int id = TakeHead();
        if (id == 0)
        {
            return 0;
        }

        Pcb p = Get(id);
        p.State = ProcessState.Running;
        p.CpuTime = 0;                     // 每次重新获得 CPU,占用时间清零
        return id;
    }

    // ─────────────────────────────────────────────────────────────
    // 链表操作
    // ─────────────────────────────────────────────────────────────

    /// <summary>挂到就绪链尾部 O(1),轮转法换出时用。</summary>
    private void AppendReady(int id)
    {
        Pcb p = Get(id);
        p.Next = 0;

        if (_readyTailId == 0)
        {
            _readyHeadId = id;
        }
        else
        {
            Get(_readyTailId).Next = id;
        }

        _readyTailId = id;
    }

    /// <summary>按优先数降序插入就绪链;优先数相同则排在已有的相等项之后(保持稳定)。</summary>
    private void InsertReadyByPriority(int id)
    {
        Pcb p = Get(id);

        // 比链首还高 → 直接成为新链首
        if (_readyHeadId == 0 || p.Priority > Get(_readyHeadId).Priority)
        {
            p.Next = _readyHeadId;
            _readyHeadId = id;

            if (_readyTailId == 0)
            {
                _readyTailId = id;
            }

            return;
        }

        // 沿链找到第一个优先数比自己小的节点,插在它前面
        int previous = _readyHeadId;
        int current = Get(previous).Next;

        while (current != 0 && Get(current).Priority >= p.Priority)
        {
            previous = current;
            current = Get(current).Next;
        }

        p.Next = current;
        Get(previous).Next = id;

        if (current == 0)
        {
            _readyTailId = id;
        }
    }

    /// <summary>摘掉就绪链链首,返回它的 ID;链空返回 0。</summary>
    private int TakeHead()
    {
        int id = _readyHeadId;
        if (id == 0)
        {
            return 0;
        }

        _readyHeadId = Get(id).Next;
        Get(id).Next = 0;

        if (_readyHeadId == 0)
        {
            _readyTailId = 0;
        }

        return id;
    }

    /// <summary>挂到完成链尾部 O(1)。</summary>
    private void MoveToFinish(int id)
    {
        Pcb p = Get(id);
        p.Next = 0;

        if (_finishTailId == 0)
        {
            _finishHeadId = id;
        }
        else
        {
            Get(_finishTailId).Next = id;
        }

        _finishTailId = id;
    }
}
