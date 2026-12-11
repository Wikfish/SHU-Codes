using System.Net.Sockets;
using System.Text;
using NetLab.Shared;

namespace NetLab.Client;

/// <summary>
/// 实验二TCP版客户端。
///
/// 对应文档2.2节对客户程序的要求：用户名口令登录、发文本或发文件、通信完自己退出。
/// socket的用法同样按2.3节的顺序：connect、send与recv、close，
/// 在.NET里就是TcpClient、NetworkStream这一套。
///
/// 这里多开了一个接收线程。原因是主线程读键盘时是阻塞的，
/// 如果socket读取也放在主线程，服务器主动发来的消息（比如被KICK）就得等用户下一次敲命令才看得见。
/// 所以读网络交给后台任务，主线程只管读键盘和发命令，两边互不影响。
/// </summary>
internal static class Program
{
    /// <summary>发文件时的分块大小，8KB一块，便于显示进度。</summary>
    private const int ChunkSize = 8 * 1024;

    // 收发分离用的共享状态

    /// <summary>保护_pending的锁（主线程写、接收线程读）。</summary>
    private static readonly object _pendingLock = new();

    /// <summary>当前正在等待的应答。同一时刻只允许一个请求（本协议是严格的一问一答）。</summary>
    private static TaskCompletionSource<ServerReply>? _pending;

    /// <summary>连接是否已经被关闭（对端关闭或出错）。</summary>
    private static volatile bool _closed;

    /// <summary>连接关闭的原因，用于提示用户。</summary>
    private static string _closedReason = "连接已关闭。";

    /// <summary>关闭原因只提示一次，避免重复刷屏。</summary>
    private static bool _closedPrinted;

    /// <summary>服务器的一条应答：整行文本+可选的数据体（+ECHO报文才有数据体）。</summary>
    private sealed record ServerReply(string Line, byte[]? Payload);

    // 入口

    private static async Task<int> Main(string[] args)
    {
        TrySetUtf8Console();

        string host = args.Length > 0 ? args[0] : Protocol.DefaultHost;
        int port = Protocol.DefaultPort;
        if (args.Length > 1 && (!int.TryParse(args[1], out port) || port < 1 || port > 65535))
        {
            Console.WriteLine($"端口参数无效：{args[1]}");
            return 2;
        }

        PrintBanner(host, port);

        // 建立TCP连接
        using var client = new TcpClient();
        try
        {
            using var connectCts = new CancellationTokenSource(5000);
            await client.ConnectAsync(host, port, connectCts.Token);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine($"连接 {host}:{port} 超时（5 秒）。请确认服务器已启动、地址和端口正确。");
            return 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"连接 {host}:{port} 失败：{ex.Message}");
            return 1;
        }

        client.NoDelay = true; // 关掉Nagle算法，保证一行小命令立即发出
        using var stream = new FramedStream(client.GetStream());

        Console.WriteLine($"已连接到服务器 {client.Client.RemoteEndPoint}");
        Console.WriteLine();

        // 启动接收线程，它独占socket的读方向
        _ = Task.Run(() => ReaderLoopAsync(stream));

        // 登录
        if (!await LoginAsync(stream))
        {
            Console.WriteLine("登录未成功，程序退出。");
            stream.Dispose();
            client.Close();
            return 3;
        }

        Console.WriteLine();
        PrintHelp();

        // 交互循环
        await CommandLoopAsync(stream);

        // 关闭连接
        stream.Dispose();
        client.Close();
        Console.WriteLine("已断开与服务器的连接，感谢使用。");
        return 0;
    }

    // 接收线程

    /// <summary>
    /// 接收线程主循环，一直读服务器发来的报文。
    /// 有人在等应答（_pending不为空）就把应答交给它，没人等就是服务器主动通知，直接打印出来。
    /// </summary>
    private static async Task ReaderLoopAsync(FramedStream stream)
    {
        try
        {
            while (true)
            {
                string? line = await stream.ReadLineAsync();

                if (line is null)
                {
                    MarkClosed("服务器已关闭连接。");
                    return;
                }

                // +ECHO后面还跟着数据体，按长度读出来
                byte[]? payload = null;
                string[] parts = Protocol.Split(line);
                if (parts.Length >= 3 && parts[0] == Protocol.EchoTag && int.TryParse(parts[^1], out int len))
                {
                    payload = await stream.ReadExactAsync(len);
                }

                var reply = new ServerReply(line, payload);

                TaskCompletionSource<ServerReply>? waiting;
                lock (_pendingLock)
                {
                    waiting = _pending;
                    _pending = null;
                }

                if (waiting is not null)
                {
                    waiting.TrySetResult(reply);
                }
                else
                {
                    // 没人等这条应答，说明是服务器主动通知，比如被KICK
                    Console.WriteLine();
                    Console.WriteLine("[服务器主动通知] " + line);
                }
            }
        }
        catch (Exception ex)
        {
            MarkClosed("连接中断：" + ex.Message);
        }
    }

    /// <summary>标记连接已关闭，同时唤醒可能在等应答的主线程，别让它一直挂着。</summary>
    private static void MarkClosed(string reason)
    {
        _closedReason = reason;
        _closed = true;

        TaskCompletionSource<ServerReply>? waiting;
        lock (_pendingLock)
        {
            waiting = _pending;
            _pending = null;
        }
        waiting?.TrySetException(new IOException(reason));
    }

    /// <summary>把关闭原因只打印一次，避免同一句提示反复出现。</summary>
    private static void ReportClosedOnce()
    {
        if (_closedPrinted) return;
        _closedPrinted = true;
        Console.WriteLine(_closedReason);
    }

    // 一问一答

    /// <summary>
    /// 发出一条命令并等待服务器的一条应答。
    /// payload不为空时在命令头之后接着发数据体，TEXT和FILE用。
    /// showProgress为true时按ChunkSize分块发送并打印进度。
    /// </summary>
    private static async Task<ServerReply?> RequestAsync(
        FramedStream stream, string line, byte[]? payload = null, bool showProgress = false)
    {
        if (_closed)
        {
            ReportClosedOnce();
            return null;
        }

        // 先把待决请求登记好再发命令，免得应答比登记先到
        var tcs = new TaskCompletionSource<ServerReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_pendingLock) { _pending = tcs; }

        // 发送
        try
        {
            await stream.WriteLineAsync(line);

            if (payload is not null && payload.Length > 0)
            {
                if (!showProgress)
                {
                    await stream.WriteRawAsync(payload, 0, payload.Length);
                }
                else
                {
                    int sent = 0;
                    while (sent < payload.Length)
                    {
                        int n = Math.Min(ChunkSize, payload.Length - sent);
                        await stream.WriteRawAsync(payload, sent, n);
                        sent += n;
                        Console.Write($"\r发送进度 {sent * 100 / payload.Length,3}%  （{sent}/{payload.Length} 字节）");
                    }
                    Console.WriteLine();
                }
            }
        }
        catch (Exception ex)
        {
            lock (_pendingLock) { _pending = null; }
            MarkClosed("发送数据失败：" + ex.Message);
            ReportClosedOnce();
            return null;
        }

        // 等接收线程把应答送回来
        try
        {
            return await tcs.Task;
        }
        catch (IOException)
        {
            return null; // 等待期间连接断了
        }
    }

    // 登录

    private static async Task<bool> LoginAsync(FramedStream stream)
    {
        Console.WriteLine("── 登录 ──");

        for (int attempt = 1; attempt <= Protocol.MaxLoginFailures + 1; attempt++)
        {
            Console.Write("用户名：");
            string? user = Console.ReadLine();
            if (user is null) return false;   // 标准输入结束
            user = user.Trim();
            if (user.Length == 0) continue;

            ServerReply? reply = await RequestAsync(stream, $"{Protocol.CmdUser} {user}");
            if (reply is null) return false;

            Console.WriteLine("服务器：" + reply.Line);

            if (reply.Line.StartsWith(Protocol.ErrPrefix))
            {
                // 服务器拒绝了这次请求（一般是格式问题），重新来
                continue;
            }

            Console.Write("口　令：");
            string password = ReadPassword();
            if (password.Length == 0) continue;

            ServerReply? reply2 = await RequestAsync(stream, $"{Protocol.CmdPass} {password}");
            if (reply2 is null) return false;

            Console.WriteLine("服务器：" + reply2.Line);

            if (reply2.Line.StartsWith(Protocol.OkPrefix)) return true;

            // 登录失败次数过多时服务器会断开连接，没必要再试
            if (reply2.Line.Contains("次数过多")) return false;
        }

        return false;
    }

    /// <summary>
    /// 读口令：终端里显示星号，输入被重定向时退回普通读一行。
    /// </summary>
    private static string ReadPassword()
    {
        if (Console.IsInputRedirected)
        {
            string? s = Console.ReadLine();
            Console.WriteLine();
            return (s ?? string.Empty).Trim();
        }

        var chars = new List<char>();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                break;
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (chars.Count > 0)
                {
                    chars.RemoveAt(chars.Count - 1);
                    Console.Write("\b \b");
                }
                continue;
            }
            if (!char.IsControl(key.KeyChar))
            {
                chars.Add(key.KeyChar);
                Console.Write('*');
            }
        }
        return new string(chars.ToArray());
    }

    // 交互命令循环

    private static async Task CommandLoopAsync(FramedStream stream)
    {
        while (true)
        {
            if (_closed)
            {
                ReportClosedOnce();
                return;
            }

            Console.Write("> ");
            string? line = Console.ReadLine();
            if (line is null) break;   // 输入结束

            line = line.Trim();
            if (line.Length == 0) continue;

            // 不以斜杠开头的按文本发送，省得每次都打/text
            if (!line.StartsWith('/'))
            {
                await SendTextAsync(stream, line);
                continue;
            }

            string[] parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts[0].ToLowerInvariant();
            string arg = parts.Length > 1 ? parts[1] : string.Empty;

            switch (cmd)
            {
                case "/help":
                case "/h":
                case "/?":
                    PrintHelp();
                    break;

                case "/text":
                case "/t":
                    if (arg.Length == 0) Console.WriteLine("用法：/text <要发送的文本>");
                    else await SendTextAsync(stream, arg);
                    break;

                case "/file":
                case "/f":
                    if (arg.Length == 0) Console.WriteLine("用法：/file <本地文件路径>");
                    else await SendFileAsync(stream, arg);
                    break;

                case "/bye":
                case "/quit":
                case "/exit":
                {
                    ServerReply? bye = await RequestAsync(stream, Protocol.CmdBye);
                    if (bye is not null) Console.WriteLine("服务器：" + bye.Line);
                    return;
                }

                default:
                    Console.WriteLine($"未知命令：{cmd}（输入 /help 查看帮助）");
                    break;
            }
        }
    }

    // 发送文本

    private static async Task SendTextAsync(FramedStream stream, string text)
    {
        byte[] data = Protocol.Utf8.GetBytes(text);

        if (data.Length > Protocol.MaxPayloadBytes)
        {
            Console.WriteLine($"文本太长：{data.Length} 字节，上限 {Protocol.MaxPayloadBytes} 字节。");
            return;
        }

        // 先发命令头（含长度），再发数据体
        ServerReply? reply = await RequestAsync(stream, $"{Protocol.CmdText} {data.Length}", data);
        if (reply is null) return;

        Console.WriteLine($"已发送文本 {data.Length} 字节，等待服务器 echo ...");
        HandleReply(reply, data, isFile: false);
    }

    // 发送文件

    private static async Task SendFileAsync(FramedStream stream, string path)
    {
        // 允许写成/file "C:\某目录\a.txt"，把两侧引号去掉
        path = path.Trim().Trim('"');

        if (!File.Exists(path))
        {
            Console.WriteLine($"找不到文件：{path}");
            return;
        }

        var info = new FileInfo(path);
        if (info.Length > Protocol.MaxPayloadBytes)
        {
            Console.WriteLine($"文件太大：{info.Length} 字节，本实验上限 {Protocol.MaxPayloadBytes} 字节（8 MB）。");
            return;
        }

        // 文件名不能带空格（协议用空格分隔字段），带空格先替换掉
        string name = info.Name.Replace(' ', '_');
        byte[] data = await File.ReadAllBytesAsync(path);

        ServerReply? reply = await RequestAsync(
            stream, $"{Protocol.CmdFile} {name} {data.Length}", data, showProgress: true);
        if (reply is null) return;

        Console.WriteLine($"文件「{name}」已发送 {data.Length} 字节，等待服务器 echo ...");
        HandleReply(reply, data, isFile: true);
    }

    // 处理服务器应答

    /// <summary>
    /// 处理应答：正常是+ECHO TEXT或+ECHO FILE，数据体在reply.Payload里；
    /// 出错时是-ERR，例如被服务器KICK。
    /// </summary>
    private static void HandleReply(ServerReply reply, byte[] sent, bool isFile)
    {
        if (reply.Line.StartsWith(Protocol.ErrPrefix) || reply.Payload is null)
        {
            Console.WriteLine("服务器：" + reply.Line);
            return;
        }

        byte[] echoed = reply.Payload;
        string[] parts = Protocol.Split(reply.Line);
        string kind = parts.Length >= 2 ? parts[1].ToUpperInvariant() : "?";

        if (kind == Protocol.KindText)
        {
            Console.WriteLine($"收到 echo 回显：{echoed.Length} 字节");
            Console.WriteLine($"  内容：{TextUtil.Preview(echoed, 200)}");
        }
        else
        {
            string fileName = parts.Length >= 3 ? parts[2] : "?";
            Console.WriteLine($"收到 echo 回显文件「{fileName}」：{echoed.Length} 字节");
        }

        Verify(sent, echoed, isFile);
    }

    /// <summary>
    /// 用SHA-256对比回显数据和发出的数据是否逐字节一致。
    /// 这是服务器确实原样回显的最直接的证据。
    /// </summary>
    private static void Verify(byte[] sent, byte[] echoed, bool isFile)
    {
        string sentHash = TextUtil.Sha256Hex(sent);
        string echoHash = TextUtil.Sha256Hex(echoed);
        bool same = sentHash == echoHash;

        Console.WriteLine($"  校验：发送 {sent.Length} 字节 / 回显 {echoed.Length} 字节 / SHA256 {(same ? "一致 ✓" : "不一致 ✗")}");
        if (isFile)
        {
            Console.WriteLine($"  发送端 SHA256 = {sentHash}");
            Console.WriteLine($"  回显端 SHA256 = {echoHash}");
        }
    }

    // 输出辅助

    private static void PrintBanner(string host, int port)
    {
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("  计算机网络实验二 · Socket 通信实验");
        Console.WriteLine("  TCP 版本 —— 客户端");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine($"  目标服务器：{host}:{port}");
        Console.WriteLine("  用法：NetLab.Client.exe [服务器IP] [端口]");
        Console.WriteLine("  已登记账号：alice/123456、bob/abc123、carol/pw2024");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine();
    }

    private static void PrintHelp()
    {
        Console.WriteLine("可用命令：");
        Console.WriteLine("  /text <文本>      发送一段文本，服务器 echo 回显后校验一致性");
        Console.WriteLine("  /file <文件路径>  发送一个文件的全部内容，服务器存档并 echo 回显");
        Console.WriteLine("  （直接输入一行文字、不以 / 开头，等同于 /text）");
        Console.WriteLine("  /help             显示本帮助");
        Console.WriteLine("  /bye              退出（先通知服务器，再断开连接）");
        Console.WriteLine();
    }

    private static void TrySetUtf8Console()
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch
        {
            // 重定向环境下可能失败，忽略
        }
    }
}
