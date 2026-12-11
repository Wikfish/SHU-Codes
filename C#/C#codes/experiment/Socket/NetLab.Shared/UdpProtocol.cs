using System.Text;

namespace NetLab.Shared;

/// <summary>
/// UDP版的应用层约定。
///
/// 和TCP版最大的不同是不需要分帧：一个数据报就是一条报文，边界由UDP保留，
/// 所以这里只定命令字、报文格式和长度上限，没有FramedStream那样的缓冲逻辑。
///
/// 客户端发给服务器：
///   USER &lt;用户名&gt;                        登录第一步
///   PASS &lt;口令&gt;                          登录第二步
///   TEXT &lt;token&gt; &lt;内容&gt;                 发一段文本，后面直接跟内容
///   FILE &lt;token&gt; &lt;文件ID&gt; &lt;总片数&gt; &lt;文件名&gt;  开始传文件，先报总数
///   DATA &lt;token&gt; &lt;文件ID&gt; &lt;序号&gt;         后跟数据体，一片一个包
///   END &lt;token&gt; &lt;文件ID&gt; &lt;SHA256&gt;        传完了，报校验值
///   BYE &lt;token&gt;                           退出
///
/// 服务器回给客户端：
///   +OK ...                                成功或提示
///   -ERR ...                               失败
///   +ECHO T &lt;内容&gt;                         文本回显
///   +ECHO F &lt;文件ID&gt; &lt;序号&gt;/&lt;总片数&gt;       后跟数据体，文件回显
/// </summary>
public static class UdpProtocol
{
    // 端口和服务端一致，TCP和UDP用同一个号不冲突
    public const int DefaultPort = 8888;

    /// <summary>客户端默认连的地址，本机自测用回环。</summary>
    public const string DefaultHost = "127.0.0.1";

    /// <summary>单个数据报里数据体的上限。以太网MTU是1500，去掉IP头和UDP头剩1472，取1024不容易触发IP分片。</summary>
    public const int MaxChunkBytes = 1024;

    /// <summary>单个文件大小上限，和TCP版保持一致。</summary>
    public const int MaxFileBytes = 8 * 1024 * 1024;

    /// <summary>一次收发的等待时间。UDP没有连接，只能靠超时判断对方还在不在。</summary>
    public const int IoTimeoutMs = 3000;

    /// <summary>会话多久没有报文就作废。</summary>
    public const int SessionTimeoutMs = 120_000;

    /// <summary>一个文件传输多久没有新片就丢弃，免得内存一直占着。</summary>
    public const int TransferTimeoutMs = 60_000;

    /// <summary>口令允许连续输错的次数。</summary>
    public const int MaxLoginFailures = 3;

    public const string CmdUser = "USER";
    public const string CmdPass = "PASS";
    public const string CmdText = "TEXT";
    public const string CmdFile = "FILE";
    public const string CmdData = "DATA";
    public const string CmdEnd = "END";
    public const string CmdBye = "BYE";

    public const string OkPrefix = "+OK";
    public const string ErrPrefix = "-ERR";
    public const string EchoText = "+ECHO T";
    public const string EchoFile = "+ECHO F";

    public static readonly Encoding Utf8 = new UTF8Encoding(false);

    /// <summary>
    /// 取出数据报开头的若干字段，剩下的字节按数据体处理。
    ///
    /// 数据体可能是二进制，不能把整包当字符串解析，所以这里按空格位置切开：
    /// 只有前面的命令字段按ASCII解码，数据体原样返回偏移量。
    /// </summary>
    public static string[] SplitDatagram(byte[] data, int length, int fieldCount, out int payloadOffset)
    {
        var fields = new List<string>(fieldCount);
        int i = 0;

        while (fields.Count < fieldCount && i < length)
        {
            int start = i;
            while (i < length && data[i] != (byte)' ') i++;
            fields.Add(Utf8.GetString(data, start, i - start));
            if (i < length) i++;   // 跳过字段之间的空格
        }

        payloadOffset = i;
        return fields.ToArray();
    }

    /// <summary>取第一个字段，用来判断报文类型。</summary>
    public static string FirstToken(byte[] data, int length)
    {
        int i = 0;
        while (i < length && data[i] != (byte)' ') i++;
        return Utf8.GetString(data, 0, i);
    }

    /// <summary>把一行命令拼成字节，用于没有数据体的报文。</summary>
    public static byte[] Text(string line) => Utf8.GetBytes(line);

    /// <summary>把命令头和数据体拼成一个数据报。数据体可能是任意字节，所以不能走字符串拼接。</summary>
    public static byte[] WithPayload(string header, byte[] payload, int offset, int count)
    {
        byte[] head = Utf8.GetBytes(header);
        var result = new byte[head.Length + count];
        Buffer.BlockCopy(head, 0, result, 0, head.Length);
        Buffer.BlockCopy(payload, offset, result, head.Length, count);
        return result;
    }
}
