using System.Collections.Generic;

namespace ProcessScheduling;

internal enum Algorithm
{
    Priority,
    RoundRobin,
}

// 一共有三条链:正在跑的那个单独用 _runId 记着(它不在就绪链里),
// 另外就是就绪链和完成链,各用头尾两个 ID 定位。
internal sealed class Scheduler
{
    private readonly Pcb[] _pcbs;          // 下标 = Id - 1,按 ID 直接取

    private int _runId;                    // 0 表示没有进程在跑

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

    public IReadOnlyList<Pcb> Processes => _pcbs;

    public int RunId => _runId;

    public Pcb Get(int id) => _pcbs[id - 1];

    // 这两个只是给打印用的,顺着链走一遍就是队列的次序
    public IEnumerable<int> ReadyChain()
    {
        int id = _readyHeadId;
        while (id != 0)
        {
            yield return id;
            id = Get(id).Next;
        }
    }

    public IEnumerable<int> FinishChain()
    {
        int id = _finishHeadId;
        while (id != 0)
        {
            yield return id;
            id = Get(id).Next;
        }
    }

    // 两种算法的初始链排法不一样:优先数法按优先数从高到低,
    // 轮转法按进入次序(这里就按 ID 顺序进)
    private void BuildInitialChain()
    {
        if (Algorithm == Algorithm.Priority)
        {
            for (int id = 1; id <= _pcbs.Length; id++)
            {
                InsertReadyByPriority(id);
            }
        }
        else
        {
            for (int id = 1; id <= _pcbs.Length; id++)
            {
                AppendReady(id);
            }
        }
    }

    // 调度开始,链首先跑
    public void DispatchFirst() => _runId = DispatchNext();

    // 走一个时间片。返回 false 表示全都跑完了
    public bool Tick()
    {
        if (_runId == 0)
        {
            return false;
        }

        Pcb run = Get(_runId);
        run.AllTime--;

        if (Algorithm == Algorithm.Priority)
        {
            run.Priority -= 3;      // 一个时间片没跑完,优先数降 3
        }
        else
        {
            run.CpuTime++;          // 轮转法只记本次已经占了几片
        }

        // 先看跑没跑完,再谈要不要换人
        if (run.AllTime <= 0)
        {
            run.State = ProcessState.Finished;
            MoveToFinish(run.Id);
            _runId = 0;
        }
        else if (Algorithm == Algorithm.Priority)
        {
            // 降完 3 之后还比链首高(或者一样高)就接着跑,否则让位。
            // 这里用 >= 是照实验说明里"高或者相同就继续"那句写的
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
            // 轮转法:本次占满一个轮转片就排到队尾
            if (run.CpuTime == run.Priority)
            {
                AppendReady(run.Id);
                run.State = ProcessState.Ready;
                _runId = 0;
            }
        }

        if (_runId == 0)
        {
            _runId = DispatchNext();
        }

        return _runId != 0;
    }

    // 从就绪链取一个出来投入运行
    private int DispatchNext()
    {
        int id = TakeHead();
        if (id == 0)
        {
            return 0;
        }

        Pcb p = Get(id);
        p.State = ProcessState.Running;
        p.CpuTime = 0;      // 不清零的话,轮转法第二次就跑不到"时间到了"这个条件
        return id;
    }

    // 挂到就绪链末尾。轮转法换出时用,有 _tailId 在所以是 O(1)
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

    // 按优先数从高到低插进去。优先数一样的排在已经有的那些后面,
    // 先来的人不会被后到的挤到前面
    private void InsertReadyByPriority(int id)
    {
        Pcb p = Get(id);

        // 比链首还高,直接当新链首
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

        // 顺着链找到第一个优先数比自己小的,插在它前面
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

    // 摘链首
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

    // 挂到完成链末尾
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
