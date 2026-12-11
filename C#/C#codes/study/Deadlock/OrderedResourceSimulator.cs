using System.Collections.Generic;

namespace Deadlock;

/// <summary>
/// 题二:有序资源使用法。
///
/// 资源按紧缺程度编号 R1、R2、R3,进程必须按递增次序申请;
/// 一旦申请过 R2,再回头申请 R1 就视为违规,直接拒绝。
/// 这样破坏了循环等待条件,死锁不会形成。
///
/// 请求写法 "类:数量",例如 2:1 表示申请一个 R2;负数表示释放;单独一个 0 表示终止。
/// </summary>
internal sealed class OrderedResourceSimulator
{
    private readonly OutputSink _out;
    private readonly List<(int ResourceClass, int Amount)>[] _claims;
    private readonly int[] _total;
    private readonly int _processCount;
    private readonly int _classCount;

    private readonly int[] _available;
    private readonly int[][] _held;
    private readonly int[] _lastClass;
    private readonly int[] _count;
    private readonly int[] _status;

    private int _seq;

    public OrderedResourceSimulator(OutputSink output, int[] totals, List<(int ResourceClass, int Amount)>[] claims)
    {
        _out = output;
        _total = totals;
        _claims = claims;
        _processCount = claims.Length;
        _classCount = totals.Length;

        _available = (int[])totals.Clone();
        _held = new int[_processCount][];
        _lastClass = new int[_processCount];
        _count = new int[_processCount];
        _status = new int[_processCount];

        for (int i = 0; i < _processCount; i++)
        {
            _held[i] = new int[_classCount];
        }
    }

    public bool Run()
    {
        _out.Line();
        _out.Line("ORDERED RESOURCE ALLOCATION");
        _out.Line($"RESOURCE TOTALS: {FormatTotals()}");

        while (true)
        {
            bool progressed = false;

            for (int i = 0; i < _processCount; i++)
            {
                if (_status[i] == 1)
                {
                    continue;
                }

                if (TryOneClaim(i))
                {
                    progressed = true;
                }

                if (AllFinished())
                {
                    _out.Line();
                    _out.Line("ALL PROCESSES FINISHED");
                    _out.Line(new string('*', 44));
                    return true;
                }
            }

            if (!progressed)
            {
                _out.Line();
                _out.Line("DEADLOCK OCCURRED, THE WHOLE WORK IS NOT COMPLETED");
                _out.Line(new string('*', 44));
                return false;
            }
        }
    }

    private bool TryOneClaim(int process)
    {
        if (_count[process] >= _claims[process].Count)
        {
            Finish(process);
            return true;
        }

        (int resourceClass, int amount) = _claims[process][_count[process]];

        if (resourceClass == 0 || amount == 0)
        {
            _count[process]++;
            Finish(process);
            return true;
        }

        if (amount < 0)
        {
            bool returned = Release(process, resourceClass, -amount);
            _count[process]++;
            return returned;
        }

        // 有序使用法的核心:不许回头申请序号更低的资源
        if (resourceClass < _lastClass[process])
        {
            _count[process]++;      // 违规的请求直接作废
            PrintRow(process, resourceClass, amount, "ORDER VIOLATED");
            return false;
        }

        // 资源不够就等着,这条请求留着下一轮再试
        if (amount > _available[resourceClass - 1])
        {
            PrintRow(process, resourceClass, amount, $"NOT ENOUGH R{resourceClass}");
            return false;
        }

        _available[resourceClass - 1] -= amount;
        _held[process][resourceClass - 1] += amount;
        _lastClass[process] = resourceClass;
        _count[process]++;

        PrintRow(process, resourceClass, amount, $"ALLOCATED, R{resourceClass} LEFT {_available[resourceClass - 1]}");
        return true;
    }

    private bool Release(int process, int resourceClass, int amount)
    {
        if (amount > _held[process][resourceClass - 1])
        {
            PrintRow(process, resourceClass, -amount, "RELEASE EXCEEDS ALLOCATION");
            return false;
        }

        _held[process][resourceClass - 1] -= amount;
        _available[resourceClass - 1] += amount;

        PrintRow(process, resourceClass, -amount, $"RETURNED, R{resourceClass} LEFT {_available[resourceClass - 1]}");
        return true;
    }

    private void Finish(int process)
    {
        for (int c = 0; c < _classCount; c++)
        {
            _available[c] += _held[process][c];
            _held[process][c] = 0;
        }

        _status[process] = 1;
        _seq++;
        _out.Line($"({_seq}) P{process + 1} FINISHED, ALL RESOURCES RETURNED");
    }

    private void PrintRow(int process, int resourceClass, int amount, string result)
    {
        _seq++;
        _out.Line($"({_seq}) P{process + 1} R{resourceClass} {amount,3}  -> {result}");
    }

    private bool AllFinished()
    {
        for (int i = 0; i < _processCount; i++)
        {
            if (_status[i] == 0)
            {
                return false;
            }
        }

        return true;
    }

    private string FormatTotals()
    {
        var parts = new string[_classCount];
        for (int c = 0; c < _classCount; c++)
        {
            parts[c] = $"R{c + 1}={_total[c]}";
        }

        return string.Join("  ", parts);
    }
}
