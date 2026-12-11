using System;

namespace FileSystemSim;

// 模拟磁盘。一整块固定大小的字节数组,按块号寻址。
// 文档给的规模:1KB 一块,一共 1024 块,合计 1MB。
internal sealed class Disk
{
    public const int BlockSize = 1024;
    public const int TotalBlocks = 1024;

    private readonly byte[] _data = new byte[TotalBlocks * BlockSize];

    // 把 source 里从 sourceOffset 开始的 count 个字节,写到 block 的 offset 处
    public void Write(int block, int offset, byte[] source, int sourceOffset, int count)
    {
        if (block < 0 || block >= TotalBlocks)
            throw new ArgumentOutOfRangeException(nameof(block), block, "块号访问越界");
        if (offset < 0 || offset >= BlockSize)
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "块内偏移访问越界");
        if (count > source.Length - sourceOffset)
            throw new ArgumentOutOfRangeException(nameof(count), count, "无法从缓冲区获得预期数量的数据");
        if (count > BlockSize - offset)
            throw new ArgumentOutOfRangeException(nameof(count), count, "块内容量不足");
        Array.Copy(source, sourceOffset, _data, block * BlockSize + offset, count);
        return;
    }

    // 从 block 的 offset 处读 count 个字节,放进 destination 的 destinationOffset 开始的位置
    public void Read(int block, int offset, byte[] destination, int destinationOffset, int count)
    {
        if (block < 0 || block >= TotalBlocks)
            throw new ArgumentOutOfRangeException(nameof(block), block, "块号访问越界");
        if (offset < 0 || offset >= BlockSize)
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "块内偏移访问越界");
        if (count > BlockSize - offset)
            throw new ArgumentOutOfRangeException(nameof(count), count, "无法从块内获得预期数量的数据");
        if (count > destination.Length - destinationOffset)
            throw new ArgumentOutOfRangeException(nameof(count), count, "缓冲区容量不足");
        Array.Copy(_data, block * BlockSize + offset, destination, destinationOffset, count);
        return;
    }

    // 整块清零
    public void ClearBlock(int block)
    {
        if (block < 0 || block >= BlockSize)
            throw new ArgumentOutOfRangeException(nameof(block), block, "块号访问越界");
        Array.Clear(_data, block * BlockSize, BlockSize);
        return;
    }

    // 全盘清零
    public void ClearAll()
    {
        Array.Clear(_data, 0, _data.Length);
        return;
    }
}
