using System.Collections.Generic;

namespace FileSystemSim;

// 磁盘空间分配器。位示图和空闲块链都实现这个接口,
// FileSystem 只认接口,不关心底下是哪一种。
internal interface IBlockAllocator
{
    // 名字,用在启动提示和对比里
    string Name { get; }

    // 还剩多少空闲块
    int FreeCount { get; }

    // 到目前为止一共检查过多少个块。这个数字用来对比两种策略的效率
    long ScanCount { get; }

    // 要 count 个块,块号随便。
    // 创建文件时传 1(两种物理结构都走这里),链接结构扩容时一次要好几个。
    // 要不到足够的块返回 false,blocks 给空数组。
    bool TryAllocate(int count, out int[] blocks);

    // 占用指定的那一个块。
    // 顺序结构扩容时新块必须紧跟在文件末尾,不能随便挑,所以要单独问一次"这块给我行不行"。
    // 该块已经占用则返回 false。
    bool TryOccupy(int block);

    // 归还一批块
    void Free(IReadOnlyList<int> blocks);
}
