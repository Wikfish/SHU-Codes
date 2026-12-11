using System;
using System.Collections;
using System.Collections.Generic;

namespace FileSystemSim;

// 位示图法管理磁盘空间。
// 一位对应一个磁盘块,true 表示已占用,false 表示空闲。
// BitArray 默认全是 false,所以一构造出来就是"全盘空闲"。
internal sealed class BitmapAllocator : IBlockAllocator
{
    private readonly BitArray _used = new(Disk.TotalBlocks);

    public string Name => "bitmap";

    public int FreeCount => CountFree();

    public long ScanCount { get; private set; }

    // 要 count 个空闲位,哪几个都行。顺手把 ScanCount 加上,
    // 记下这次一共检查了多少个位。
    public bool TryAllocate(int count, out int[] blocks)
    {
        if (count > Disk.TotalBlocks)
            throw new ArgumentOutOfRangeException(nameof(count), count, "请求分配的块数超出块数上限");
        if (count > FreeCount)
        {
            blocks = Array.Empty<int>();
            return false;
        }
        blocks = new int[count];
        int blocksOffset = 0;
        int i = 0;
        for (; blocksOffset < count; i++) 
        {
            if (!_used[i])
            {
                blocks[blocksOffset] = i;
                _used[i] = true;
                blocksOffset++;
            }
        }
        ScanCount += i;
        return true;
    }

    public void Free(IReadOnlyList<int> blocks)
    {
        foreach(int block in blocks)
        {
            _used[block] = false;
        }
        return;
    }

    public bool TryOccupy(int block)
    {
        ScanCount++;
        if (_used[block])
            return false;
        _used[block] = true;
        return true;
    }

    private int CountFree()
    {
        int count = 0;
        for(int i =0; i < Disk.TotalBlocks;i++)
        {
            if (!_used[i])
            {
                count++;
            }
        }
        return count;
    }
}
