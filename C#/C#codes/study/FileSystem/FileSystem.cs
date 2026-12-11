using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FileSystemSim;

// 文件系统的核心。上面接着命令层,下面用 Disk 存数据、用 IBlockAllocator 管空闲块。
//
// 两种物理结构的差别只体现在读写路径上:
//   顺序结构:第 i 个块就是 startBlock + i,扩容时新块必须紧跟在末尾
//   链接结构:第 i 个块靠 _next 表一路跳过去,扩容时可以随便拿块
internal sealed class FileSystem
{
    // 磁盘上存的是字节,字符串和字节之间统一用 UTF-8 转
    private static readonly Encoding TextEncoding = Encoding.UTF8;

    private readonly Disk _disk;
    private readonly IBlockAllocator _allocator;
    private readonly Directory _directory = new();
    private readonly OpenFileTable _openFiles = new();

    // 链接结构的"下一块表"(类似 FAT):下标是块号,值是下一块号,-1 表示链尾
    private readonly int[] _next = new int[Disk.TotalBlocks];

    public FileSystem(Disk disk, IBlockAllocator allocator)
    {
        _disk = disk;
        _allocator = allocator;
        Array.Fill(_next, -1);
    }

    public Directory Directory => _directory;

    public IBlockAllocator Allocator => _allocator;

    public OpenFileTable OpenFiles => _openFiles;

    // 创建文件。新建的文件只占一个起始块,大小为 0。
    // 失败时 message 说明原因。
    public bool Create(string name, FileStructType type, FilePermission permission, out string message)
    {
        // 太长的名字要先拦住。不拦的话能建出来,但之后按名字永远找不到
        if (name.Length > Directory.MaxNameLength)
        {
            message = $"文件名最长 {Directory.MaxNameLength} 个字符,收到 {name.Length} 个";
            return false;
        }
        if (_directory.Find(name) != null) 
        {
            message = $"文件{name}已存在";
            return false;
        }
        // 先看目录满没满。不然块分到手了却加不进目录,那块就白占着
        if (_directory.Count >= Directory.MaxFiles)
        {
            message = "目录已满";
            return false;
        }
        int[] blocks;
        if(!_allocator.TryAllocate(1, out blocks))
        {
            message = $"磁盘空间不足，文件{name}创建失败";
            return false;
        }

        DirectoryEntry entry = new DirectoryEntry(name, type, blocks[0], 1, permission);
        if (!_directory.TryAdd(entry)) 
        {
            message = "目录已满";
            return false;
        }

        message = $"文件{name}创建成功";
        return true;
    }

    // 删除文件。已经打开的文件不允许删。
    public bool Delete(string name, out string message)
    {
        DirectoryEntry? entry = _directory.Find(name);
        if (entry == null)
        {
            message = $"文件{name}不存在";
            return false;
        }
        if(entry.IsOpen)
        {
            message = $"文件{name}已打开，无法删除";
            return false;
        }

        // 把块还回分配器。链接结构顺手把 _next 清干净,
        // 免得这些块以后被别的文件复用还带着旧指针
        int[] blocks = CollectBlocks(entry);
        _allocator.Free(blocks);

        _directory.Remove(name);
        message = $"文件{name}删除成功，回收 {blocks.Length} 个块";
        return true;
    }

    // 打开文件,返回句柄;失败返回 -1。
    // 要检查:文件存在、没被打开、打开文件表没满、权限足够。
    public int Open(string name, FileAccessMode mode, out string message)
    {
        DirectoryEntry? entry = _directory.Find(name);
        
        if (entry == null)
        {
            message = $"文件{name}不存在";
            return -1;
        }
        if (entry.IsOpen)
        {
            message = $"文件{name}已打开，无法重复打开";
            return -1;
        }
        if (_openFiles.Count >= OpenFileTable.MaxOpenFiles) 
        {
            message = "打开文件表已满";
            return -1;
        }
        FilePermission p = mode == FileAccessMode.Read ? FilePermission.Read : FilePermission.Write;
        if (entry.Permission.HasFlag(p))
        {
            entry.IsOpen = true;
            message = $"文件{name}打开成功";
            return _openFiles.Add(new OpenFileEntry(entry, mode));
        }
        message = "权限不足";
        return -1;
    }

    // 关闭文件,释放打开文件表里的槽位,目录项的 IsOpen 也要清掉
    public bool Close(int handle, out string message)
    {
        OpenFileEntry? openFileEntry = _openFiles.Get(handle);
        if (openFileEntry == null) 
        {
            message = $"无效句柄{handle}";
            return false;
        }

        _openFiles.Remove(handle);
        openFileEntry.Entry.IsOpen = false;
        message = $"句柄{handle}对应文件成功关闭";
        return true;
    }

    // 往打开的文件里追加内容。需要扩容时按物理结构分别处理。
    public bool Write(int handle, string text, out string message)
    {
        OpenFileEntry? openFileEntry = _openFiles.Get(handle);
        if (openFileEntry == null)
        {
            message = $"无效句柄{handle}";
            return false;
        }

        if (openFileEntry.Mode != FileAccessMode.Write)
        {
            message = $"文件{openFileEntry.Name}不是以写模式打开的";
            return false;
        }

        DirectoryEntry entry = openFileEntry.Entry;
        byte[] data = TextEncoding.GetBytes(text);

        if (data.Length == 0)
        {
            message = "写入内容为空";
            return false;
        }

        // 末尾位置:文件里的第几块 + 块内偏移
        int blockIndex = entry.FileSize / Disk.BlockSize;
        int offset = entry.FileSize % Disk.BlockSize;

        // 文件正好填满一整块时,末尾落在下一块的开头,而那块还没分配。
        // 这种情况不能往当前块写任何东西,数据全部放到后面新分配的块里。
        bool atBoundary = entry.FileSize > 0 && offset == 0;

        // 当前块:正常情况下是末尾所在的块;边界情况下退回到最后一个已分配的块,
        // 链接结构要从那里把链接下去
        int currentBlock = atBoundary
            ? ResolveBlock(entry, entry.BlockCount - 1)
            : ResolveBlock(entry, blockIndex);

        openFileEntry.CurrentBlock = currentBlock;
        openFileEntry.CurrentOffset = offset;

        int divide = atBoundary ? 0 : Math.Min(Disk.BlockSize - offset, data.Length);
        byte[] firstData = data[..divide];
        byte[] lastData = data[divide..];

        // 剩下的数据按块切开,一段占一块
        byte[][] lastParts = lastData.Length == 0
            ? Array.Empty<byte[]>()
            : lastData.Chunk(Disk.BlockSize).ToArray();

        int requireCounts = lastParts.Length;
        int[] blocks = Array.Empty<int>();

        if (requireCounts > 0)
        {
            // 先看总数够不够,省得下面白折腾
            if (requireCounts > _allocator.FreeCount)
            {
                message = $"写入失败:需要 {requireCounts} 个块,磁盘只剩 {_allocator.FreeCount} 个";
                return false;
            }

            if (entry.StructType == FileStructType.Sequential)
            {
                int start = entry.StartBlock + entry.BlockCount;

                for (int i = 0; i < requireCounts; i++)
                {
                    if (!_allocator.TryOccupy(start + i))
                    {
                        // 占到一半失败,把已经占到的还回去
                        for (int j = 0; j < i; j++)
                        {
                            _allocator.Free(new[] { start + j });
                        }

                        message = $"写入失败:需要 {requireCounts} 块连续空间,磁盘上没有";
                        return false;
                    }
                }
            }
            else if (entry.StructType == FileStructType.Linked)
            {
                if (!_allocator.TryAllocate(requireCounts, out blocks))
                {
                    message = $"写入失败:需要 {requireCounts} 个块,磁盘空间不足";
                    return false;
                }

                // 新块可能是别人用过的,先把它们自己的链断开,
                // 免得旧的下一块指针串到别的文件里去
                for (int i = 0; i < blocks.Length; i++)
                {
                    _next[blocks[i]] = -1;
                }
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(entry.StructType), entry.StructType, $"未知的文件结构 {entry.StructType}");
            }
        }

        // 先把当前块剩下的空间填掉
        int writeBlock = currentBlock;

        if (firstData.Length > 0)
        {
            _disk.Write(writeBlock, offset, firstData, 0, firstData.Length);
        }

        // 再一段一段往后写
        for (int i = 0; i < requireCounts; i++)
        {
            int target;

            if (entry.StructType == FileStructType.Sequential)
            {
                target = entry.StartBlock + entry.BlockCount + i;
            }
            else
            {
                target = blocks[i];
                _next[writeBlock] = target;      // 把链接上
            }

            _disk.Write(target, 0, lastParts[i], 0, lastParts[i].Length);
            writeBlock = target;
        }

        // 记账
        entry.FileSize += data.Length;
        entry.BlockCount += requireCounts;

        openFileEntry.CurrentOffset = entry.FileSize % Disk.BlockSize;
        openFileEntry.CurrentBlock = ResolveBlock(entry, entry.FileSize / Disk.BlockSize);

        message = $"写入成功,共 {data.Length} 字节";
        return true;
    }

    // 从打开文件的当前位置读 length 个字节。失败返回 null。
    public string? Read(int handle, int length, out string message)
    {
        OpenFileEntry? openFileEntry = _openFiles.Get(handle);
        if (openFileEntry == null)
        {
            message = $"无效句柄{handle}";
            return null;
        }

        if (openFileEntry.Mode != FileAccessMode.Read)
        {
            message = $"文件{openFileEntry.Name}不是以读模式打开的";
            return null;
        }

        DirectoryEntry entry = openFileEntry.Entry;

        // 游标记的是块号,先换算成"文件里的第几块",才能知道读到哪了
        int blockIndex = IndexOfBlock(entry, openFileEntry.CurrentBlock);

        if (blockIndex < 0)
        {
            message = "读写位置无效";
            return null;
        }

        long position = (long)blockIndex * Disk.BlockSize + openFileEntry.CurrentOffset;
        long remain = entry.FileSize - position;

        if (remain <= 0)
        {
            message = "已经读到文件末尾";
            return string.Empty;
        }

        // 不许读到文件大小之外,那块后面可能是上一个文件留下的数据
        if (length > remain)
        {
            length = (int)remain;
        }

        if (length <= 0)
        {
            message = "读取长度必须大于 0";
            return null;
        }

        byte[] buffer = new byte[length];
        int read = 0;
        int currentBlock = openFileEntry.CurrentBlock;
        int offset = openFileEntry.CurrentOffset;

        while (read < length)
        {
            int canRead = Math.Min(length - read, Disk.BlockSize - offset);
            _disk.Read(currentBlock, offset, buffer, read, canRead);

            read += canRead;
            offset += canRead;

            if (read < length)
            {
                offset = 0;
                currentBlock = NextBlockOf(entry, currentBlock);
            }
        }

        openFileEntry.CurrentBlock = currentBlock;
        openFileEntry.CurrentOffset = offset;

        message = $"读取成功,共 {read} 字节";
        return TextEncoding.GetString(buffer, 0, read);
    }

    // 改权限
    public bool Chmod(string name, FilePermission permission, out string message)
    {
        DirectoryEntry? entry = _directory.Find(name);

        if (entry == null)
        {
            message = $"文件{name}不存在";
            return false;
        }

        entry.Permission = permission;
        message = $"文件{name}的权限改为 {Directory.Describe(permission)}";
        return true;
    }

    // 复制文件。源文件要已经关闭,目标文件不能重名。
    public bool Copy(string from, string to, FileStructType type, out string message)
    {
        DirectoryEntry? source = _directory.Find(from);

        if (source == null)
        {
            message = $"源文件{from}不存在";
            return false;
        }

        if (source.IsOpen)
        {
            message = $"源文件{from}正在使用,无法复制";
            return false;
        }

        if (_directory.Find(to) != null)
        {
            message = $"文件{to}已存在";
            return false;
        }

        // 目标先按读写权限建出来,不然源文件是只读的话目标也写不进去。
        // 复制完再把权限改回和源文件一致
        if (!Create(to, type, FilePermission.Read | FilePermission.Write, out message))
        {
            return false;
        }

        if (source.FileSize == 0)
        {
            DirectoryEntry? emptyCopy = _directory.Find(to);

            if (emptyCopy != null)
            {
                emptyCopy.Permission = source.Permission;
            }

            message = $"文件{from}已复制为{to}(空文件)";
            return true;
        }

        int sourceHandle = Open(from, FileAccessMode.Read, out message);

        if (sourceHandle < 0)
        {
            Delete(to, out _);
            return false;
        }

        string? content = Read(sourceHandle, source.FileSize, out message);
        Close(sourceHandle, out _);

        if (content == null)
        {
            Delete(to, out _);
            return false;
        }

        int targetHandle = Open(to, FileAccessMode.Write, out message);

        if (targetHandle < 0)
        {
            Delete(to, out _);
            return false;
        }

        bool written = Write(targetHandle, content, out message);
        Close(targetHandle, out _);

        if (!written)
        {
            Delete(to, out _);
            return false;
        }

        DirectoryEntry? copy = _directory.Find(to);

        if (copy != null)
        {
            copy.Permission = source.Permission;
        }

        message = $"文件{from}已复制为{to}";
        return true;
    }

    // 列出目录里的所有文件
    public void List()
    {
        Console.WriteLine($"===== 目录 {_directory.Count}/{Directory.MaxFiles} =====");

        if (_directory.Count == 0)
        {
            Console.WriteLine("(空)");
        }
        else
        {
            for (int i = 0; i < _directory.Entries.Count; i++)
            {
                Console.WriteLine($"  {i,2}  {_directory.Entries[i]}");
            }
        }

        Console.WriteLine($"空闲块 {_allocator.FreeCount},累计扫描 {_allocator.ScanCount}");
    }

    // 沿物理结构走一步,拿下一块的块号。走到链尾返回 -1。
    private int NextBlockOf(DirectoryEntry entry, int blockNo)
    {
        if (entry.StructType == FileStructType.Sequential)
        {
            return blockNo + 1;
        }

        return _next[blockNo];
    }

    // 反查:这个块号是文件里的第几块。找不到返回 -1。
    private int IndexOfBlock(DirectoryEntry entry, int blockNo)
    {
        int index = 0;
        int current = entry.StartBlock;

        while (current != -1 && index <= entry.BlockCount)
        {
            if (current == blockNo)
            {
                return index;
            }

            current = NextBlockOf(entry, current);
            index++;
        }

        return -1;
    }

    // 列出一个文件占的所有块。链接结构顺手把 _next 清掉
    private int[] CollectBlocks(DirectoryEntry entry)
    {
        if (entry.StructType == FileStructType.Sequential)
        {
            int[] blocks = new int[entry.BlockCount];

            for (int i = 0; i < entry.BlockCount; i++)
            {
                blocks[i] = entry.StartBlock + i;
            }

            return blocks;
        }

        List<int> linked = new List<int>();
        int current = entry.StartBlock;

        while (current != -1)
        {
            linked.Add(current);

            int next = _next[current];
            _next[current] = -1;
            current = next;
        }

        return linked.ToArray();
    }

    // 把"文件里的第 index 块"翻译成磁盘块号。index 从 0 开始,0 就是 StartBlock。
    // 顺序结构靠加法,链接结构沿 _next 表走。越界返回 -1。
    private int ResolveBlock(DirectoryEntry entry, int index)
    {
        if (entry.StructType == FileStructType.Sequential)
        {
            return entry.StartBlock + index;
        }

        int current = entry.StartBlock;

        for (int i = 0; i < index; i++)
        {
            current = _next[current];

            if (current == -1)
            {
                return -1;
            }
        }

        return current;
    }
}
