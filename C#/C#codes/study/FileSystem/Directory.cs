using System;
using System.Collections.Generic;

namespace FileSystemSim;

// 一个目录项,对应文档里 DirectoryEntry 那张表
internal sealed class DirectoryEntry
{
    public DirectoryEntry(string name, FileStructType structType, int startBlock, int blockCount, FilePermission permission)
    {
        Name = name;
        StructType = structType;
        StartBlock = startBlock;
        BlockCount = blockCount;
        Permission = permission;
        CreatedAt = DateTime.Now;
    }

    public string Name { get; }

    public FileStructType StructType { get; }

    public FilePermission Permission { get; set; }

    // 起始块号
    public int StartBlock { get; set; }

    // 文件大小,字节
    public int FileSize { get; set; }

    // 占用块数
    public int BlockCount { get; set; }

    // 是否已打开
    public bool IsOpen { get; set; }

    public DateTime CreatedAt { get; }

    // 能省不少日志输出
    public override string ToString()
        => $"{Name}  type={StructType}  size={FileSize}  blocks={BlockCount}  " +
           $"start={StartBlock}  perm={Directory.Describe(Permission)}  open={(IsOpen ? "yes" : "no")}";
}

// 单级目录,最多放 MaxFiles 个文件
internal sealed class Directory
{
    public const int MaxFiles = 50;
    public const int MaxNameLength = 20;

    private readonly List<DirectoryEntry> _entries = new();

    public int Count => _entries.Count;

    public IReadOnlyList<DirectoryEntry> Entries => _entries;

    // 按名字找,找不到返回 null
    public DirectoryEntry? Find(string name)
    {
        if (name.Length > MaxNameLength)
            return null;
        return _entries.Find(entry => entry.Name == name);
    }

    // 加一个目录项。名字重复或者目录满了返回 false
    public bool TryAdd(DirectoryEntry entry)
    {
        if (_entries.Count == MaxFiles) 
            return false;
        if (_entries.Find(x => x.Name == entry.Name) != null) 
            return false;

        _entries.Add(entry);
        return true;
    }

    // 按名字删掉一个目录项,找不到返回 false
    public bool Remove(string name)
    {
        if (_entries.RemoveAll(x => x.Name == name) > 0) 
            return true;
        return false;
    }

    // 把权限翻译成 rw- 这种短写法,List 和 chmod 都要用
    public static string Describe(FilePermission permission)
    {
        string read = permission.HasFlag(FilePermission.Read) ? "r" : "-";
        string write = permission.HasFlag(FilePermission.Write) ? "w" : "-";
        string exec = permission.HasFlag(FilePermission.Exec) ? "x" : "-";
        return read + write + exec;
    }

    // 把 "rw" 这样的文本解析成权限。"rw"/"r"/"w"/"rwx" 都认
    public static bool TryParse(string text, out FilePermission permission)
    {
        permission = FilePermission.None;
        string lower = text.ToLowerInvariant();

        foreach (char c in lower)
        {
            switch (c)
            {
                case 'r': permission |= FilePermission.Read; break;
                case 'w': permission |= FilePermission.Write; break;
                case 'x': permission |= FilePermission.Exec; break;
                default: return false;
            }
        }

        return true;
    }
}
