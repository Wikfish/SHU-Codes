using System.Security.Cryptography;
using System.Text;

namespace NetLab.Shared;

/// <summary>文本和哈希相关的小工具，服务器和客户端共用。</summary>
public static class TextUtil
{
    /// <summary>
    /// 把一段数据转成能安全打印的预览串：换行、回车、制表符转成\r、\n、\t的写法，
    /// 其它控制字符用问号代替，最多显示maxChars个字符。
    /// 直接往控制台打原始字节容易把终端搞乱，所以先过一遍这里。
    /// </summary>
    public static string Preview(byte[] data, int maxChars = 60)
    {
        if (data.Length == 0) return "(空)";

        string text = Protocol.Utf8.GetString(data);
        var sb = new StringBuilder();
        foreach (char c in text)
        {
            if (sb.Length >= maxChars) { sb.Append('…'); break; }
            if (c == '\r') sb.Append("\\r");
            else if (c == '\n') sb.Append("\\n");
            else if (c == '\t') sb.Append("\\t");
            else if (char.IsControl(c)) sb.Append('?');
            else sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>计算SHA-256并转成大写十六进制。用来验证echo回来的数据与发出的完全一致。</summary>
    public static string Sha256Hex(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
}
