using System;

namespace Deadlock;

/// <summary>
/// 题一:银行家算法。按实验指导书图 2.1(主控)、2.2(死锁处理)、2.3(safe 函数)实现。
///
/// 请求序列里每个数字的含义:
///   n > 0  申请 n 个资源
///   n &lt; 0  释放 |n| 个资源
///   n = 0  进程终止
/// </summary>
internal sealed class BankerSimulator
{
    private readonly OutputSink _out;
    private readonly int[][] _claim;
    private readonly int[] _maxClaim;
    private readonly int _processCount;
    private readonly int _resourceTotal;
    private readonly bool _usePrevention;

    private readonly int[] _allocation;
    private readonly int[] _status;
    private readonly int[] _count;
    private readonly bool[] _deadlocked;

    private int _remainder;
    private int _seq;
    private bool _stopEarly;

    public BankerSimulator(OutputSink output, int[][] claim, int[] maxClaim, bool usePrevention, int resourceTotal)
    {
        _out = output;
        _claim = claim;
        _maxClaim = maxClaim;
        _usePrevention = usePrevention;
        _resourceTotal = resourceTotal;
        _processCount = claim.Length;

        _allocation = new int[_processCount];
        _status = new int[_processCount];
        _count = new int[_processCount];
        _deadlocked = new bool[_processCount];
        _remainder = resourceTotal;
    }

    /// <summary>跑完整个模拟。返回 true 表示所有进程都正常结束。</summary>
    public bool Run()
    {
        // 图 2.1 的第一道检查:最大需求量不能超过系统资源总数
        for (int i = 0; i < _processCount; i++)
        {
            if (_maxClaim[i] > _resourceTotal)
            {
                _out.Line("MAXIMUM CLAIM EXCEEDS TOTAL RESOURCES");
                return false;
            }
        }

        _out.Line();
        _out.Line("THE SYSTEM ALLOCTION PROCESS IS AS FOLLOWS:");
        _out.Line("PROCESS CLAIM ALLOCATION REMAINDER");

        while (true)
        {
            bool progressed = false;

            // 一轮里让每个还没结束的进程都往前走一步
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
                    _out.Line("THE WHOLE WORK IS COMPLETED");
                    _out.Line(new string('*', 44));
                    return true;
                }

                if (_stopEarly)
                {
                    break;
                }
            }

            // 一整轮下来谁都没能动,说明卡住了
            if (!progressed || _stopEarly)
            {
                _out.Line("DEADLOCK OCCURRED, THE WHOLE WORK IS NOT COMPLETED");
                _out.Line(new string('*', 44));
                return false;
            }
        }
    }

    /// <summary>处理现行进程的一次请求,返回是否真的推进了状态。</summary>
    private bool TryOneClaim(int process)
    {
        // 序列跑完了还没遇到 0,就当它结束
        if (_count[process] >= _claim[process].Length)
        {
            Finish(process);
            return true;
        }

        int amount = _claim[process][_count[process]];

        if (amount == 0)
        {
            _count[process]++;
            Finish(process);
            return true;
        }

        if (amount < 0)
        {
            bool released = Release(process, -amount);
            _count[process]++;      // 释放失败也算这条请求用掉了
            return released;
        }

        // 图 2.1 的第二道检查:申请量不能超过最大需求量
        if (_allocation[process] + amount > _maxClaim[process])
        {
            _count[process]++;
            PrintRow(process, amount);
            _out.Line("CLAIM EXCEEDS MAXIMUM CLAIM");
            return false;
        }

        // 资源不够或者不安全时,这条请求留着,下一轮再试
        if (Request(process, amount))
        {
            _count[process]++;
            return true;
        }

        return false;
    }

    /// <summary>图 2.2:一次分配请求的处理流程。</summary>
    private bool Request(int process, int amount)
    {
        // 一、剩余资源够不够
        if (amount > _remainder)
        {
            PrintRow(process, amount);
            _out.Line($"THE REMAINDER IS LESS THAN PROCESS {process + 1} CLAIMS");

            if (!_usePrevention)
            {
                // 不预防:把这个进程标成卡死,让后面的申请继续走,死锁自然暴露
                _deadlocked[process] = true;
            }
            else if (HasDeadlockedProcess())
            {
                // 预防模式下还有进程卡死,说明前面已经出问题,收工
                _stopEarly = true;
            }

            return false;
        }

        // 二、先假定这次分配成立
        _allocation[process] += amount;
        _remainder -= amount;

        // 三、试算安全性
        if (IsSafe())
        {
            PrintRow(process, amount);
            _out.Line($"RESOURCE IS ALLOCATED TO PROCESS {process + 1}");
            return true;
        }

        if (_usePrevention)
        {
            // 不安全,撤回假定分配
            _allocation[process] -= amount;
            _remainder += amount;

            PrintRow(process, amount);
            _out.Line("IF ALLOCATED,DEADLOCK MAY OCCUR");
            return false;
        }

        // 不用预防算法,明知可能死锁也照分
        PrintRow(process, amount);
        _out.Line("IF ALLOCATED,DEADLOCK MAY OCCUR, RESOURCE IS ALLOCATED ANYWAY");
        return true;
    }

    /// <summary>图 2.3:safe 函数。判定当前状态下还会不会死锁。</summary>
    private bool IsSafe()
    {
        var held = (int[])_allocation.Clone();
        var pending = new bool[_processCount];

        for (int i = 0; i < _processCount; i++)
        {
            pending[i] = _status[i] == 0;
        }

        int available = _remainder;
        bool progress = true;

        while (progress)
        {
            progress = false;

            bool anyPending = false;
            for (int i = 0; i < _processCount; i++)
            {
                if (pending[i])
                {
                    anyPending = true;
                    break;
                }
            }

            if (!anyPending)
            {
                break;      // 全部进程都已能完成
            }

            for (int i = 0; i < _processCount; i++)
            {
                if (!pending[i])
                {
                    continue;
                }

                // 已占的资源加上剩余资源,够它用满最大需求量,就说明它能跑完
                if (held[i] + available >= _maxClaim[i])
                {
                    available += held[i];
                    held[i] = 0;
                    pending[i] = false;
                    progress = true;
                    break;      // 有进展就重新从头扫一遍
                }
            }
        }

        for (int i = 0; i < _processCount; i++)
        {
            if (pending[i])
            {
                return false;   // 还有进程永远完不成
            }
        }

        return true;
    }

    private void Finish(int process)
    {
        int returned = _allocation[process];
        _allocation[process] = 0;
        _remainder += returned;
        _status[process] = 1;

        PrintRow(process, 0);
        _out.Line($"PROCESS {process + 1} HAS FINISHED, RETURN ITS RESURSE");
    }

    private bool Release(int process, int amount)
    {
        if (amount > _allocation[process])
        {
            PrintRow(process, -amount);
            _out.Line("RELEASE EXCEEDS ALLOCATION");
            return false;
        }

        _allocation[process] -= amount;
        _remainder += amount;

        PrintRow(process, -amount);
        _out.Line($"PROCESS {process + 1} RETURNS {amount} RESOURCES");
        return true;
    }

    private void PrintRow(int process, int claim)
    {
        _seq++;
        _out.Line($"({_seq}){process + 1} {claim} {_allocation[process]} {_remainder}");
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

    private bool HasDeadlockedProcess()
    {
        for (int i = 0; i < _processCount; i++)
        {
            if (_deadlocked[i])
            {
                return true;
            }
        }

        return false;
    }
}
