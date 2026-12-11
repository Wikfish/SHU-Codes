using System;

namespace FileSystemSim;

// 文件的物理结构
internal enum FileStructType
{
    // 顺序结构:文件占用一段连续的磁盘块
    Sequential,

    // 链接结构:块可以分散,靠"下一块号"串起来
    Linked,
}

// 存取权限,可以按位组合
[Flags]
internal enum FilePermission
{
    None = 0,
    Read = 1,
    Write = 2,
    Exec = 4,
}

// 打开文件时申请的模式
internal enum FileAccessMode
{
    Read,
    Write,
}
