using System;
using System.IO;
using System.Text;

namespace Deadlock;

/// <summary>
/// 输出通道。屏幕和文件同时写,文件路径为空时只写屏幕。
/// 对应流程图里最后那步"关闭输出文件"。
/// </summary>
internal sealed class OutputSink : IDisposable
{
    private readonly StreamWriter? _file;

    public OutputSink(string? filePath)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            _file = new StreamWriter(filePath, append: false, new UTF8Encoding(false));
        }
    }

    public void Line(string text = "")
    {
        Console.WriteLine(text);
        _file?.WriteLine(text);
    }

    public void Dispose()
    {
        _file?.Dispose();
    }
}

/// <summary>
/// 输入文件里常见两种行:OPTION =0 和 CLAIM OF PROCESS 1 IS: 1 2 3。
/// 统一取 '=' 或 ':' 后面的那一段来解析数字。
/// </summary>
internal static class InputLine
{
    public static string Tail(string line)
    {
        int cut = Math.Max(line.LastIndexOf(':'), line.LastIndexOf('='));
        return cut < 0 ? line : line[(cut + 1)..];
    }

    public static int[] Ints(string line)
    {
        string tail = Tail(line);
        var parts = tail.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
        var values = new int[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            values[i] = int.Parse(parts[i]);
        }

        return values;
    }

    public static int Single(string line) => Ints(line)[0];

    /// <summary>从 "CLAIM OF PROCESS 3 IS: ..." 这类行里抠出进程号。</summary>
    public static int ProcessNumber(string line)
    {
        int start = line.IndexOf("PROCESS", StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return 0;
        }

        start += "PROCESS".Length;
        int end = start;
        while (end < line.Length && !char.IsDigit(line[end]))
        {
            end++;
        }

        int begin = end;
        while (end < line.Length && char.IsDigit(line[end]))
        {
            end++;
        }

        return end > begin ? int.Parse(line[begin..end]) : 0;
    }
}
