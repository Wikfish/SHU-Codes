using System;
using System.Collections.Generic;

namespace FileSystemSim;

// 空闲块链法管理磁盘空间。
// 所有空闲块串成一条链,分配时从链上摘,回收时挂回去。
// C# 里不用像文档那样手工 malloc/free 节点,LinkedList<int> 就是现成的链。
internal sealed class ChainAllocator : IBlockAllocator
{
    private readonly LinkedList<int> _free = new();

    public ChainAllocator()
    {
        for(int i =0;i<Disk.TotalBlocks;i++)
        {
            _free.AddLast(i);
        }
    }

    public string Name => "chain";

    public int FreeCount => _free.Count;

    public long ScanCount { get; private set; }

    // 从链头往下摘 count 个,块号是什么都无所谓。
    // 顺手把 ScanCount 加上,记下这次一共摸过多少个节点。
    public bool TryAllocate(int count, out int[] blocks)
    {
        if(count > Disk.TotalBlocks)
        {
            blocks = Array.Empty<int>();
            return false;
        }
        if (count > FreeCount) 
        {
            blocks = Array.Empty<int>();
            return false;
        }
        blocks = new int[count];
        int blocksOffset = 0;
        for (; blocksOffset < count; blocksOffset++)
        {
            blocks[blocksOffset] = _free.First!.Value;
            _free.RemoveFirst();
        }
        ScanCount += blocksOffset;
        return true;
    }

    public void Free(IReadOnlyList<int> blocks)
    {
        List<int> check = new List<int>(blocks.Count);
        foreach(int block in blocks)
        {
            if (block < 0 || block >= Disk.TotalBlocks) 
            {
                throw new ArgumentOutOfRangeException(nameof(block), block, "归还的块号非法");
            }
            bool exist = false;
            for (int i = 0; i < check.Count; i++)
            {
                if (check[i] == block)
                {
                    exist = true;
                    break;
                }
            }
            if (!exist)
                check.Add(block);
        }

        foreach(int block in check)
        {
            _free.AddLast(block);
        }
        return;
    }

    public bool TryOccupy(int block)
    {
        if (block < 0 || block >= Disk.TotalBlocks)
        {
            throw new ArgumentOutOfRangeException(nameof(block), block, "请求的块号非法");
        }
        LinkedListNode<int>? currentNode = _free.First;
        if (currentNode == null) 
        {
            return false;
        }
        int i = 0;
        while (true)   
        {
            i++;
            if (currentNode.Value == block)
            {
                _free.Remove(currentNode);
                ScanCount += i;
                return true;
            }
            if (currentNode.Next == null)
            {
                ScanCount += i;
                return false;
            }
            currentNode= currentNode.Next;
        }
    }
}
