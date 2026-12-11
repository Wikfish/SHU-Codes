using System;
using System.Linq;
using System.Runtime.CompilerServices;

namespace FileSystemSim;

// 命令层。把一行文本拆成命令和参数,转成 FileSystem 的调用。
//
// 支持的命令(方括号里是可选参数):
//   create <名字> <seq|link> [权限]   权限默认 rw
//   delete <名字>
//   open   <名字> <r|w>              打开成功会打印句柄
//   close  <句柄>
//   write  <句柄> <内容>
//   read   <句柄> <字节数>
//   chmod  <名字> <权限>
//   copy   <源> <目标> <seq|link>
//   ls
//   help
//   exit
internal sealed class CommandLoop
{
    private readonly FileSystem _fs;

    private readonly char[] _divide = { ' ', '\t', '\n', '\r' };

    private static readonly string[] _commands =
    {
        "create",
        "delete",
        "open",
        "close",
        "write",
        "read",
        "chmod",
        "copy",
        "ls",
        "exit",
        "help",
    };

    public enum ErrorType
    {
        Invalid,
        TooShort,
        ExecuteFailure
    }
    public CommandLoop(FileSystem fileSystem)
    {
        _fs = fileSystem;
    }

    // 交互模式:打印提示符,一行一条命令,输入 exit 结束
    public void RunInteractive()
    {
        while (true)
        {
            Console.WriteLine("> ");
            string? input = Console.ReadLine();
            if (input == null)
                return;
            input = input.Trim();
            if(input.Length==0)
                continue;

            if (!Execute(input)) return;

        }
    }

    // 脚本模式:逐行执行。空行和 # 开头的行跳过,方便在脚本里写注释
    public void RunScript(string[] lines)
    {
        foreach (string line in lines)
        {
            string trimmed = line.Trim();

            if (trimmed.Length == 0 || trimmed.StartsWith("#"))
            {
                continue;
            }

            // Execute 返回 false 说明遇到 exit,后面的行不用跑了
            if (!Execute(trimmed))
            {
                return;
            }
        }

        return;
    }

    // 执行一条命令。拆参数的时候先按空格分,write 后面的内容要允许带空格
    public bool Execute(string line)
    {
        var parts = line.Split(_divide, 2);
        // 第一次分割分出参数1
        parts[0] = parts[0].ToLower();
        
        int cmdIndex = 0;
        while (true)
        {
            if (parts[0] == _commands[cmdIndex])
            {
                break;
            }
            cmdIndex++;
            if(cmdIndex>=_commands.Length)
            {
                ErrorPrint(ErrorType.Invalid);
                return true;
            }
        }
        // 检查参数1是否是已知命令，并得出其命令类型
        string[] parameters = Array.Empty<string>();
        if (_commands[cmdIndex] == "write" && parts.Length >= 2)
        {
            parameters = parts[1].TrimStart(_divide).Split(_divide, 2);
            if (parameters.Length < 2)
            {
                ErrorPrint(ErrorType.TooShort);
                return true;
            }
            parameters[1] = parameters[1].TrimStart();
        }
        else if (parts.Length >= 2) 
        {
            parameters = parts[1].TrimStart(_divide).Split(_divide, StringSplitOptions.RemoveEmptyEntries);
        }

        switch (cmdIndex)
        {
            case 0:   // create <名字> <seq|link> [权限]
            {
                if (parameters.Length < 2)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                if (!TryParseStructType(parameters[1], out FileStructType type))
                {
                    ErrorPrint(ErrorType.Invalid, $"文件结构只能是 seq 或 link,收到:{parameters[1]}");
                    return true;
                }

                FilePermission permission = FilePermission.Read | FilePermission.Write;

                if (parameters.Length >= 3 && !Directory.TryParse(parameters[2], out permission))
                {
                    ErrorPrint(ErrorType.Invalid, $"权限只能是 r、w、rw 这类组合,收到:{parameters[2]}");
                    return true;
                }

                _fs.Create(parameters[0], type, permission, out string message0);
                Console.WriteLine(message0);
                break;
            }

            case 1:   // delete <名字>
            {
                if (parameters.Length < 1)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                _fs.Delete(parameters[0], out string message1);
                Console.WriteLine(message1);
                break;
            }

            case 2:   // open <名字> <r|w>
            {
                if (parameters.Length < 2)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                string modeText = parameters[1].ToLowerInvariant();
                FileAccessMode mode;

                if (modeText == "r")
                {
                    mode = FileAccessMode.Read;
                }
                else if (modeText == "w")
                {
                    mode = FileAccessMode.Write;
                }
                else
                {
                    ErrorPrint(ErrorType.Invalid, $"打开方式只能是 r 或 w,收到:{parameters[1]}");
                    return true;
                }

                int handle2 = _fs.Open(parameters[0], mode, out string message2);
                Console.WriteLine(message2);

                if (handle2 >= 0)
                {
                    Console.WriteLine($"句柄:{handle2}");
                }

                break;
            }

            case 3:   // close <句柄>
            {
                if (parameters.Length < 1)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                if (!int.TryParse(parameters[0], out int handle3))
                {
                    ErrorPrint(ErrorType.Invalid, $"句柄应该是数字,收到:{parameters[0]}");
                    return true;
                }

                _fs.Close(handle3, out string message3);
                Console.WriteLine(message3);
                break;
            }

            case 4:   // write <句柄> <内容>
            {
                if (parameters.Length < 2)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                if (!int.TryParse(parameters[0], out int handle4))
                {
                    ErrorPrint(ErrorType.Invalid, $"句柄应该是数字,收到:{parameters[0]}");
                    return true;
                }

                _fs.Write(handle4, parameters[1], out string message4);
                Console.WriteLine(message4);
                break;
            }

            case 5:   // read <句柄> <字节数>
            {
                if (parameters.Length < 2)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                if (!int.TryParse(parameters[0], out int handle5))
                {
                    ErrorPrint(ErrorType.Invalid, $"句柄应该是数字,收到:{parameters[0]}");
                    return true;
                }

                if (!int.TryParse(parameters[1], out int length5))
                {
                    ErrorPrint(ErrorType.Invalid, $"读取长度应该是数字,收到:{parameters[1]}");
                    return true;
                }

                string? content5 = _fs.Read(handle5, length5, out string message5);
                Console.WriteLine(message5);

                if (content5 != null)
                {
                    Console.WriteLine($"内容:{content5}");
                }

                break;
            }

            case 6:   // chmod <名字> <权限>
            {
                if (parameters.Length < 2)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                if (!Directory.TryParse(parameters[1], out FilePermission permission6))
                {
                    ErrorPrint(ErrorType.Invalid, $"权限只能是 r、w、rw 这类组合,收到:{parameters[1]}");
                    return true;
                }

                _fs.Chmod(parameters[0], permission6, out string message6);
                Console.WriteLine(message6);
                break;
            }

            case 7:   // copy <源> <目标> <seq|link>
            {
                if (parameters.Length < 3)
                {
                    ErrorPrint(ErrorType.TooShort);
                    return true;
                }

                if (!TryParseStructType(parameters[2], out FileStructType type7))
                {
                    ErrorPrint(ErrorType.Invalid, $"文件结构只能是 seq 或 link,收到:{parameters[2]}");
                    return true;
                }

                _fs.Copy(parameters[0], parameters[1], type7, out string message7);
                Console.WriteLine(message7);
                break;
            }

            case 8:   // ls,没有参数
                _fs.List();
                break;

            case 9:   // exit,没有参数
                return false;

            case 10:  // help,没有参数
                PrintHelp();
                break;
        }
        return true;
    }

    // 打印命令一览,help 命令用
    public static void PrintHelp()
    {
        Console.WriteLine("create <名字> <seq|link> [权限]   新建文件,权限默认 rw");
        Console.WriteLine("delete <名字>                    删除文件");
        Console.WriteLine("open   <名字> <r|w>              打开文件,返回句柄");
        Console.WriteLine("close  <句柄>                    关闭文件");
        Console.WriteLine("write  <句柄> <内容>             追加写入");
        Console.WriteLine("read   <句柄> <字节数>           从当前位置读取");
        Console.WriteLine("chmod  <名字> <权限>             改权限,如 r、w、rw");
        Console.WriteLine("copy   <源> <目标> <seq|link>    复制文件");
        Console.WriteLine("ls                               列出目录");
        Console.WriteLine("exit                             退出");
    }

    // 把 seq / link 转成枚举,大小写不敏感
    private static bool TryParseStructType(string text, out FileStructType type)
    {
        switch (text.ToLowerInvariant())
        {
            case "seq":
                type = FileStructType.Sequential;
                return true;
            case "link":
                type = FileStructType.Linked;
                return true;
            default:
                type = FileStructType.Sequential;
                return false;
        }
    }

    public static void ErrorPrint(ErrorType type, string? detail = null)
    {
        string message = type switch
        {
            ErrorType.Invalid => "未知命令",
            ErrorType.TooShort => "命令缺少参数",
            ErrorType.ExecuteFailure => "操作失败",
            _ => "未定义的错误类型"
        };
        
        Console.WriteLine($"错误：{message}");
        Console.WriteLine($"详情：{detail}");
        Console.WriteLine("输入 help 以查看帮助");
    }
}
