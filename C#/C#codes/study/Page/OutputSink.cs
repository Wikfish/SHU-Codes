using System;
using System.IO;
using System.Text;

namespace Page;

// TODO(你):屏幕和文件同时输出。
// 和 study\Deadlock\OutputSink.cs 里的几乎一样,可以直接参考那个改。
// 要求:
//   1. 构造函数把文件打开(路径为空就只写屏幕)
//   2. Line() 同时写到 Console 和文件
//   3. Dispose() 关掉文件
internal sealed class OutputSink : IDisposable
{
    private readonly StreamWriter? _file;
    public OutputSink(string? filePath)
    {
        if(!string.IsNullOrWhiteSpace(filePath))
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
