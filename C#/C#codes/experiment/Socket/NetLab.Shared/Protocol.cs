namespace NetLab.Shared;

/// <summary>
/// 应用层协议定义，服务器和客户端共用。
///
/// TCP只保证字节按顺序到达，不保证“发一次就收一次”。一次send的100字节，对方可能分两次收到；
/// 连续两次send，对方也可能一次读全，这就是常说的粘包和半包。
/// 所以这里约定：每条报文都是一行命令（以\r\n结尾），后面可选跟一段原始数据体，
/// 数据体的长度写在命令行里，接收方按长度精确读取。
///
/// 客户端发给服务器：
///   USER &lt;用户名&gt;      报用户名，登录第一步
///   PASS &lt;口令&gt;        报口令，登录第二步
///   TEXT &lt;字节数&gt;      后面跟数据体，发送一段文本
///   FILE &lt;文件名&gt; &lt;字节数&gt;  后面跟数据体，发送一个文件
///   BYE                 请求退出
///
/// 服务器回给客户端：
///   +OK &lt;说明&gt;          成功或提示
///   -ERR &lt;原因&gt;         失败
///   +ECHO TEXT &lt;字节数&gt;  后面跟数据体，回显文本
///   +ECHO FILE &lt;文件名&gt; &lt;字节数&gt;  后面跟数据体，回显文件
/// </summary>
public static class Protocol
{
    // 网络参数

    /// <summary>默认端口。实验文档2.3.1.3建议不要用1~1024的保留端口，所以取8888。</summary>
    public const int DefaultPort = 8888;

    /// <summary>默认监听地址：0.0.0.0表示本机所有网卡。回环自测（127.0.0.1）不会触发防火墙提示。</summary>
    public const string DefaultHost = "127.0.0.1";

    /// <summary>报文分隔符。用\r\n而不是\n，是为了和Telnet等标准文本协议习惯一致。</summary>
    public const string NewLine = "\r\n";

    /// <summary>UTF-8，且不带BOM。中文用户名、中文文件名、中文文本内容都要能正确传输。</summary>
    public static readonly System.Text.Encoding Utf8 = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    // 安全上限，防止对端乱报长度把内存撑爆

    /// <summary>单行命令的最大字节数。</summary>
    public const int MaxLineBytes = 4096;

    /// <summary>单次TEXT/FILE数据体的最大字节数：8 MB。超过就拒绝，避免一次分配过多内存。</summary>
    public const int MaxPayloadBytes = 8 * 1024 * 1024;

    /// <summary>口令允许连续输错的次数，超过则服务器断开连接。</summary>
    public const int MaxLoginFailures = 3;

    // 客户端命令字

    public const string CmdUser = "USER";
    public const string CmdPass = "PASS";
    public const string CmdText = "TEXT";
    public const string CmdFile = "FILE";
    public const string CmdBye = "BYE";

    // 服务器应答字

    /// <summary>成功应答前缀。</summary>
    public const string OkPrefix = "+OK";

    /// <summary>失败应答前缀。</summary>
    public const string ErrPrefix = "-ERR";

    /// <summary>回显应答前缀，完整形式是+ECHO TEXT .../+ECHO FILE ...</summary>
    public const string EchoTag = "+ECHO";

    /// <summary>回显种类：文本。</summary>
    public const string KindText = "TEXT";

    /// <summary>回显种类：文件。</summary>
    public const string KindFile = "FILE";

    /// <summary>把一行命令拆成若干字段（连续空格视为一个分隔符）。</summary>
    public static string[] Split(string line)
        => line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
