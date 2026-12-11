using System;
using System.Collections.Generic;
using System.Linq;

namespace FileSystemSim;

// 打开文件表里的一项,对应文档里的 OpenFileTable 结构
internal sealed class OpenFileEntry
{
    public OpenFileEntry(DirectoryEntry entry, FileAccessMode mode)
    {
        Entry = entry;
        Mode = mode;
        CurrentBlock = entry.StartBlock;
        CurrentOffset = 0;
    }

    // 直接握住目录项。大小、起始块、权限都从它取,不用再回目录查一次,
    // 也不会像下标那样因为别的文件被删而失效
    public DirectoryEntry Entry { get; }

    // 文件名,打印时方便
    public string Name => Entry.Name;

    public FileAccessMode Mode { get; }

    // 当前读写到哪一块
    public int CurrentBlock { get; set; }

    // 当前读写偏移,字节
    public int CurrentOffset { get; set; }
}

// 打开文件表。句柄就是槽位下标,关掉之后那个槽位可以复用。
internal sealed class OpenFileTable
{
    public const int MaxOpenFiles = 10;

    private readonly List<OpenFileEntry?> _slots = new(MaxOpenFiles);

    // 当前打开的文件数(null 的槽不算)
    public int Count => _slots.Count(x => x != null);

    public OpenFileTable()
    {
        for (int i = 0; i < MaxOpenFiles; i++) 
        {
            _slots.Add(null);
        }
    }

    // 往表里放一项,返回句柄;表满了返回 -1
    public int Add(OpenFileEntry entry)
    {
        int emptyIndex = _slots.FindIndex(x => x == null);
        if(emptyIndex == -1)
            return -1;
        _slots[emptyIndex] = entry;
        return emptyIndex;
    }

    // 按句柄取,句柄无效返回 null
    public OpenFileEntry? Get(int handle)
    {
        if (handle < 0 || handle >= MaxOpenFiles) 
            return null;
        return _slots[handle];
    }

    // 按句柄移除
    public void Remove(int handle)
    {
        if(handle < 0 || handle >= MaxOpenFiles)
            return;

        _slots[handle] = null;
        return;
    }
}
