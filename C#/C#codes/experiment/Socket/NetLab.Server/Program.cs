using System.Net;
using System.Net.Sockets;
using System.Text;
using NetLab.Shared;

namespace NetLab.Server;

/// <summary>
/// 实验二TCP版服务器，采用重复服务器模型。
///
/// 调用顺序和文档2.3节一致：TcpListener依次完成socket、bind、listen，
/// 然后循环accept，接到一个客户就处理登录、收数据、回显，处理完关闭连接再回到accept。
///
/// 重复服务器就是同一时刻只服务一个客户。其他客户此时三次握手其实已经完成，
/// 但数据没人处理，要等前一个客户离开，这是文档2.2节给出的模型。
/// 主线程会一直卡在accept或read上，所以键盘命令LIST、KICK、EXIT放在另一个线程里，
/// 见StartConsoleThread。
/// </summary>
internal static class Program
{
    // 可调参数

    /// <summary>服务器监听端口，可用第一个命令行参数覆盖。</summary>
    private static int _port = Protocol.DefaultPort;

    /// <summary>
    /// 客户端登录后允许的最长空闲时间（毫秒），超时服务器主动断开。
    ///
    /// 这个对重复服务器很关键：万一某个客户登录后一直不发命令也不退出，
    /// 主线程就卡在它的read上，整个服务器等于被一个人占住。
    /// 真实系统一般用select、非阻塞或多线程处理，这里用超时兜底。
    /// </summary>
    private const int IdleTimeoutMs = 120_000;

    /// <summary>登录阶段的超时（毫秒）：连上来却不输入用户名口令的客户会被踢掉。</summary>
    private const int LoginTimeoutMs = 60_000;

    /// <summary>收到的文件存放目录。</summary>
    private static readonly string ReceivedDir = Path.Combine(AppContext.BaseDirectory, "received");

    /// <summary>日志文件（写在程序运行目录下）。</summary>
    private static readonly string LogFile = Path.Combine(AppContext.BaseDirectory, "server.log");

    // 共享状态
    // 主线程（服务客户）和键盘线程（LIST、KICK、EXIT）都会碰到这些字段，
    // 可能同时被改的都用_stateLock保护。

    private static readonly object _stateLock = new();
    private static readonly object _consoleLock = new();

    /// <summary>服务器是否继续运行。EXIT命令会把它置为false。</summary>
    private static volatile bool _running = true;

    /// <summary>监听器。</summary>
    private static TcpListener? _listener;

    /// <summary>当前正在服务的客户；重复服务器同一时刻最多一个，所以只需一个字段。</summary>
    private static ActiveConnection? _active;

    /// <summary>连接序号，每接入一个客户+1。</summary>
    private static int _seq;

    // 统计信息
    private static int _totalConn;
    private static int _totalLoginOk;
    private static int _totalLoginFail;
    private static int _totalText;
    private static int _totalFile;
    private static long _rxBytes;
    private static long _txBytes;

    /// <summary>用于通知所有阻塞点“服务器要关了”。</summary>
    private static readonly CancellationTokenSource _shutdownCts = new();

    private static StreamWriter? _logWriter;

    /// <summary>一条正在服务的连接的上下文。</summary>
    private sealed class ActiveConnection
    {
        public int Id;
        public string User = "(登录中)";
        public string Remote = "?";
        public DateTime Since;
        public TcpClient Client = null!;
        public FramedStream Stream = null!;
    }

    // 入口

    private static async Task<int> Main(string[] args)
    {
        TrySetUtf8Console();

        if (!TryParseArgs(args)) return 2;

        Directory.CreateDirectory(ReceivedDir);
        try
        {
            _logWriter = new StreamWriter(LogFile, append: true, Protocol.Utf8) { AutoFlush = true };
        }
        catch (Exception ex)
        {
            // 日志文件写不了不算致命错误，控制台照常输出
            Log("警告：无法创建日志文件 " + LogFile + "：" + ex.Message, ConsoleColor.Yellow);
        }

        PrintBanner();

        // 先把键盘命令线程拉起来，这样后面卡在accept上时也能用EXIT退出
        StartConsoleThread();

        // 创建监听器，TcpListener内部已经做完了socket、bind、listen
        _listener = new TcpListener(IPAddress.Any, _port);
        try
        {
            _listener.Start();
        }
        catch (Exception ex)
        {
            Log("监听端口 " + _port + " 失败：" + ex.Message, ConsoleColor.Red);
            Log("（端口被占用时可换一个：NetLab.Server.exe <端口号>）", ConsoleColor.Yellow);
            return 1;
        }

        Log($"服务器已启动，监听 0.0.0.0:{_port}（重复服务器：同一时间只服务一个客户）", ConsoleColor.Green);
        Log($"收到文件的存放目录：{ReceivedDir}", ConsoleColor.DarkGray);
        Log("输入 HELP 查看服务器控制台命令。", ConsoleColor.DarkGray);
        Console.WriteLine();

        // 主循环：accept、服务、关闭，然后回到accept
        await AcceptLoopAsync();

        Log("服务器已停止，端口已释放。", ConsoleColor.Green);
        _logWriter?.Dispose();
        return 0;
    }

    private static bool TryParseArgs(string[] args)
    {
        if (args.Length == 0) return true;

        if (!int.TryParse(args[0], out int port) || port < 1024 || port > 65535)
        {
            Console.WriteLine($"端口参数无效：{args[0]}（允许 1024~65535，实验文档建议避开 1~1024 的保留端口）");
            return false;
        }
        _port = port;
        return true;
    }

    // accept循环

    /// <summary>
    /// 重复服务器的核心循环。
    /// </summary>
    private static async Task AcceptLoopAsync()
    {
        while (_running)
        {
            TcpClient client;

            try
            {
                // 阻塞在这里，直到有客户连进来
                client = await _listener!.AcceptTcpClientAsync(_shutdownCts.Token);
            }
            catch (OperationCanceledException)
            {
                break; // EXIT命令导致取消
            }
            catch (ObjectDisposedException)
            {
                break; // 监听器已关闭
            }
            catch (SocketException ex)
            {
                if (!_running) break;
                Log("accept 失败：" + ex.Message, ConsoleColor.Red);
                continue;
            }

            // serve不返回就不会去接下一个客户，这就是重复服务器的做法
            await ServeOneClientAsync(client);
        }
    }

    /// <summary>完整处理一个客户：登录、收数据并回显、断开。</summary>
    private static async Task ServeOneClientAsync(TcpClient client)
    {
        int connId = Interlocked.Increment(ref _seq);
        string remote = client.Client.RemoteEndPoint?.ToString() ?? "未知地址";
        client.NoDelay = true; // 关掉Nagle算法，让一行小命令立刻发出去，便于观察交互

        var conn = new ActiveConnection
        {
            Id = connId,
            Remote = remote,
            Since = DateTime.Now,
            Client = client,
            Stream = new FramedStream(client.GetStream()),
        };

        lock (_stateLock)
        {
            _active = conn;
            _totalConn++;
        }

        Log($"[连接#{connId}] 客户已接入：{remote}", ConsoleColor.Cyan);

        using CancellationTokenSource sessionCts =
            CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token);

        string? user = null;
        try
        {
            // 登录校验
            user = await LoginAsync(conn, sessionCts.Token);
            if (user is null) return; // 登录失败/客户在登录前离开

            lock (_stateLock) { _totalLoginOk++; }
            conn.User = user;
            Log($"[连接#{connId}] 用户 {user} 登录成功，开始接收数据", ConsoleColor.Green);

            // 收数据并回显
            await CommandLoopAsync(conn, user, sessionCts.Token);
        }
        catch (TimeoutException ex)
        {
            Log($"[连接#{connId}] {ex.Message}", ConsoleColor.Yellow);
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
            Log($"[连接#{connId}] 服务器关闭，连接被强制断开", ConsoleColor.Yellow);
        }
        catch (IOException ex)
        {
            Log($"[连接#{connId}] 连接中断：{ex.Message}", ConsoleColor.Yellow);
        }
        catch (Exception ex)
        {
            Log($"[连接#{connId}] 未预期的异常：{ex.GetType().Name} {ex.Message}", ConsoleColor.Red);
        }
        finally
        {
            try { conn.Stream.Dispose(); } catch { /* 已关闭就忽略 */ }
            try { client.Close(); } catch { /* 已关闭就忽略 */ }

            lock (_stateLock) { _active = null; }

            Log($"[连接#{connId}] 连接已关闭（用户：{user ?? "未通过登录"}）", ConsoleColor.DarkGray);

            // 队列里还有人等着的话提示一下
            if (_running && _listener is not null)
            {
                try
                {

                    if (_listener.Pending())
                        Log("注意：还有客户在 TCP 队列中等待（重复服务器一次只能服务一个客户）。", ConsoleColor.DarkYellow);
                }
                catch { /* 监听器已关闭 */ }
            }
        }
    }

    // 登录

    /// <summary>
    /// 登录流程：先收USER再收PASS，最多试3次。
    /// 成功返回用户名，失败或客户离开返回null。
    /// </summary>
    private static async Task<string?> LoginAsync(ActiveConnection conn, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= Protocol.MaxLoginFailures; attempt++)
        {
            // 读用户名
            string? line = await ReadLineWithTimeoutAsync(conn.Stream, LoginTimeoutMs, ct);
            if (line is null)
            {
                Log($"[连接#{conn.Id}] 客户在登录前就断开了", ConsoleColor.DarkGray);
                return null;
            }

            string[] parts = Protocol.Split(line);
            if (parts.Length < 2 || !parts[0].Equals(Protocol.CmdUser, StringComparison.OrdinalIgnoreCase))
            {
                await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 格式错误：第一条命令应为 USER <用户名>", ct);
                Log($"[连接#{conn.Id}] 收到非法首命令：{TextUtil.Preview(Protocol.Utf8.GetBytes(line))}", ConsoleColor.Yellow);
                continue;
            }

            string user = parts[1];
            await conn.Stream.WriteLineAsync($"{Protocol.OkPrefix} 收到用户 {user}，请输入口令：PASS <口令>", ct);

            // 读口令
            string? passLine = await ReadLineWithTimeoutAsync(conn.Stream, LoginTimeoutMs, ct);
            if (passLine is null)
            {
                Log($"[连接#{conn.Id}] 客户在输入口令前断开", ConsoleColor.DarkGray);
                return null;
            }

            string[] passParts = Protocol.Split(passLine);
            if (passParts.Length < 2 || !passParts[0].Equals(Protocol.CmdPass, StringComparison.OrdinalIgnoreCase))
            {
                await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 格式错误：应为 PASS <口令>", ct);
                continue;
            }

            string password = passParts[1];

            // 判断身份是否合法
            if (Auth.TryLogin(user, password))
            {
                await conn.Stream.WriteLineAsync($"{Protocol.OkPrefix} 登录成功，欢迎 {user}！（第 {attempt} 次尝试）", ct);
                Log($"[连接#{conn.Id}] 登录成功：{user}（第 {attempt} 次尝试）", ConsoleColor.Green);
                return user;
            }

            Interlocked.Increment(ref _totalLoginFail);
            Log($"[连接#{conn.Id}] 登录失败：用户 {user} 口令错误（第 {attempt}/{Protocol.MaxLoginFailures} 次）",
                ConsoleColor.Yellow);
            await conn.Stream.WriteLineAsync(
                $"{Protocol.ErrPrefix} 用户名或口令错误（第 {attempt}/{Protocol.MaxLoginFailures} 次）", ct);
        }

        await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 登录失败次数过多，服务器断开连接", ct);
        Log($"[连接#{conn.Id}] 连续 {Protocol.MaxLoginFailures} 次登录失败，断开该连接", ConsoleColor.Yellow);
        return null;
    }

    // 业务循环：收数据并回显

    private static async Task CommandLoopAsync(ActiveConnection conn, string user, CancellationToken ct)
    {
        while (true)
        {
            string? line = await ReadLineWithTimeoutAsync(conn.Stream, IdleTimeoutMs, ct);
            if (line is null)
            {
                Log($"[连接#{conn.Id}] 客户端主动断开了连接", ConsoleColor.DarkGray);
                return;
            }

            if (line.Length == 0) continue;

            string[] parts = Protocol.Split(line);
            string cmd = parts[0].ToUpperInvariant();

            switch (cmd)
            {
                case Protocol.CmdText:
                    await HandleTextAsync(conn, user, parts, ct);
                    break;

                case Protocol.CmdFile:
                    await HandleFileAsync(conn, user, parts, ct);
                    break;

                case Protocol.CmdBye:
                    await conn.Stream.WriteLineAsync($"{Protocol.OkPrefix} 再见，{user}！", ct);
                    Log($"[连接#{conn.Id}] 用户 {user} 请求退出（BYE）", ConsoleColor.Cyan);
                    return;

                case Protocol.CmdUser:
                case Protocol.CmdPass:
                    await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 已经登录过了，无需再次发送 {cmd}", ct);
                    break;

                default:
                    await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 未知命令：{cmd}", ct);
                    break;
            }
        }
    }

    /// <summary>处理TEXT：按长度读数据体，打印到控制台，再原样echo回客户端。</summary>
    private static async Task HandleTextAsync(ActiveConnection conn, string user, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 2 || !int.TryParse(parts[1], out int len)
            || len < 0 || len > Protocol.MaxPayloadBytes)
        {
            await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} TEXT 格式错误，应为 TEXT <字节数>", ct);
            return;
        }

        // 按长度精确读取数据体，不会多读也不会少读
        byte[] data = await conn.Stream.ReadExactAsync(len, ct);
        Interlocked.Add(ref _rxBytes, data.Length);
        Interlocked.Increment(ref _totalText);

        Log($"[连接#{conn.Id}] 收到 {user} 的文本 {data.Length} 字节：{TextUtil.Preview(data)}", ConsoleColor.White);

        // 原样回传
        await conn.Stream.WriteLineAsync($"{Protocol.EchoTag} {Protocol.KindText} {data.Length}", ct);
        await conn.Stream.WriteRawAsync(data, 0, data.Length, ct);
        Interlocked.Add(ref _txBytes, data.Length);

        Log($"[连接#{conn.Id}] 已 echo 回显 {data.Length} 字节", ConsoleColor.Cyan);
    }

    /// <summary>处理FILE：按长度读整个文件内容，存到received/目录，再原样echo回客户端。</summary>
    private static async Task HandleFileAsync(ActiveConnection conn, string user, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 3 || !int.TryParse(parts[2], out int len)
            || len < 0 || len > Protocol.MaxPayloadBytes)
        {
            await conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} FILE 格式错误，应为 FILE <文件名> <字节数>", ct);
            return;
        }

        // 只取文件名部分，防止客户端用../把文件写到别处
        string fileName = Path.GetFileName(parts[1]);
        if (string.IsNullOrWhiteSpace(fileName)) fileName = "unnamed.bin";

        byte[] data = await conn.Stream.ReadExactAsync(len, ct);
        Interlocked.Add(ref _rxBytes, data.Length);
        Interlocked.Increment(ref _totalFile);

        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string savePath = Path.Combine(ReceivedDir, $"conn{conn.Id}_{stamp}_{fileName}");
        await File.WriteAllBytesAsync(savePath, data, ct);

        string hash = TextUtil.Sha256Hex(data);
        Log($"[连接#{conn.Id}] 收到 {user} 的文件「{fileName}」{data.Length} 字节", ConsoleColor.White);
        Log($"            已保存到 {savePath}", ConsoleColor.DarkGray);
        Log($"            SHA256 = {hash}", ConsoleColor.DarkGray);

        // 原样回传
        await conn.Stream.WriteLineAsync($"{Protocol.EchoTag} {Protocol.KindFile} {fileName} {data.Length}", ct);
        await conn.Stream.WriteRawAsync(data, 0, data.Length, ct);
        Interlocked.Add(ref _txBytes, data.Length);

        Log($"[连接#{conn.Id}] 已 echo 回显「{fileName}」{data.Length} 字节", ConsoleColor.Cyan);
    }

    // 带超时的读取

    /// <summary>
    /// 读一行，超过timeoutMs毫秒还没有数据就抛TimeoutException。
    /// 每次读都挂一个超时令牌，服务器整体关闭时全局令牌也会取消，
    /// 上层据此区分是本次读超时还是服务器要关了。
    /// </summary>
    private static async Task<string?> ReadLineWithTimeoutAsync(FramedStream stream, int timeoutMs, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            return await stream.ReadLineAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // 不是因为服务器关闭，而是本次读超时
            throw new TimeoutException($"等待客户端数据超时（{timeoutMs / 1000} 秒无数据），服务器主动断开该连接。");
        }
    }

    // 控制台命令线程

    /// <summary>
    /// 单独一个后台线程读键盘，主线程可以安心卡在accept或read上。
    /// </summary>
    private static void StartConsoleThread()
    {
        var thread = new Thread(ConsoleCommandLoop)
        {
            IsBackground = true,
            Name = "console-cmd",
        };
        thread.Start();
    }

    private static void ConsoleCommandLoop()
    {
        while (_running)
        {
            string? line;
            try
            {
                line = Console.ReadLine();
            }
            catch
            {
                return;
            }

            if (line is null) return; // 标准输入已关闭，控制台命令不可用，服务器继续被动运行

            line = line.Trim();
            if (line.Length == 0) continue;

            string cmd = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0].ToUpperInvariant();

            switch (cmd)
            {
                case "HELP":
                case "?":
                    PrintHelp();
                    break;

                case "LIST":
                    ShowCurrentClient();
                    break;

                case "STATS":
                    ShowStats();
                    break;

                case "KICK":
                    KickCurrentClient();
                    break;

                case "EXIT":
                case "QUIT":
                    RequestShutdown();
                    return;

                default:
                    Log("未知命令：" + cmd + "（输入 HELP 查看可用命令）", ConsoleColor.Yellow);
                    break;
            }
        }
    }

    /// <summary>显示当前正被服务的客户，重复服务器任何时候最多一个。</summary>
    private static void ShowCurrentClient()
    {
        ActiveConnection? conn;
        lock (_stateLock) conn = _active;

        if (conn is null)
        {
            Log("当前没有客户连接（服务器空闲，正在 accept 处等待新客户）。", ConsoleColor.Cyan);
            return;
        }

        int seconds = (int)(DateTime.Now - conn.Since).TotalSeconds;
        Log($"当前连接：#{conn.Id}  用户：{conn.User}  来源：{conn.Remote}  已连接 {seconds} 秒", ConsoleColor.Cyan);
    }

    /// <summary>显示累计统计。</summary>
    private static void ShowStats()
    {
        Log($"累计连接 {_totalConn} 次；登录成功 {_totalLoginOk} 次、失败 {_totalLoginFail} 次；"
            + $"收到文本 {_totalText} 条、文件 {_totalFile} 个；"
            + $"收 {_rxBytes} 字节、发 {_txBytes} 字节。", ConsoleColor.Cyan);
    }

    /// <summary>
    /// 主动断开当前客户。
    /// 先给客户发一条-ERR说明原因，再直接关掉socket。
    /// 关掉socket会让主线程正在阻塞的那个read立刻抛异常，从而回到accept循环。
    /// </summary>
    private static void KickCurrentClient()
    {
        ActiveConnection? conn;
        lock (_stateLock) conn = _active;

        if (conn is null)
        {
            Log("当前没有已连接的客户，无需 KICK。", ConsoleColor.Yellow);
            return;
        }

        Log($"正在强制断开 连接#{conn.Id}（用户：{conn.User}）...", ConsoleColor.Yellow);

        try
        {
            // 控制台线程是同步的，这里用GetAwaiter().GetResult()等异步写完成
            conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 你已被服务器端强制断开连接").GetAwaiter().GetResult();
        }
        catch
        {
            // 对方已经断了就忽略
        }

        try
        {
            conn.Client.Close(); // 关键：关闭socket解除主线程的阻塞
        }
        catch
        {
            // 忽略
        }
    }

    /// <summary>
    /// 关闭服务器。
    /// 先置标志位，再取消令牌把accept和read唤醒，最后关掉监听器和当前连接。
    /// </summary>
    private static void RequestShutdown()
    {
        if (!_running) return;
        _running = false;

        Log("收到 EXIT 指令，正在关闭服务器（先断开当前客户、再停止监听）...", ConsoleColor.Yellow);

        ActiveConnection? conn;
        lock (_stateLock) conn = _active;

        if (conn is not null)
        {
            try
            {
                conn.Stream.WriteLineAsync($"{Protocol.ErrPrefix} 服务器即将关闭，连接被断开").GetAwaiter().GetResult();
            }
            catch { /* 忽略 */ }

            try { conn.Client.Close(); } catch { /* 忽略 */ }
        }

        try { _shutdownCts.Cancel(); } catch { /* 忽略 */ }
        try { _listener?.Stop(); } catch { /* 忽略 */ }
    }

    // 输出辅助

    private static void PrintBanner()
    {
        WriteLine("═══════════════════════════════════════════════════════", ConsoleColor.DarkCyan);
        WriteLine("  计算机网络实验二 · Socket 通信实验", ConsoleColor.DarkCyan);
        WriteLine("  TCP 版本 —— 服务器（重复服务器模型）", ConsoleColor.DarkCyan);
        WriteLine("═══════════════════════════════════════════════════════", ConsoleColor.DarkCyan);
        WriteLine("  已登记账号（实验用，口令明文）：", ConsoleColor.Gray);
        foreach (var kv in Auth.Accounts)
            WriteLine($"    {kv.Key,-8} / {kv.Value}", ConsoleColor.Gray);
        WriteLine("  用法：NetLab.Server.exe [端口，默认 8888]", ConsoleColor.Gray);
        WriteLine("═══════════════════════════════════════════════════════", ConsoleColor.DarkCyan);
        Console.WriteLine();
    }

    private static void PrintHelp()
    {
        WriteLine("服务器控制台命令：", ConsoleColor.Cyan);
        WriteLine("  LIST    查看当前连接的客户（重复服务器同一时刻最多一个）", ConsoleColor.Gray);
        WriteLine("  STATS   查看累计连接数、收发字节数等统计", ConsoleColor.Gray);
        WriteLine("  KICK    强制断开当前客户（对应实验要求「服务器可控制关闭连接」）", ConsoleColor.Gray);
        WriteLine("  EXIT    关闭服务器并退出（对应实验要求「服务器程序可控制退出」）", ConsoleColor.Gray);
        WriteLine("  HELP    显示本帮助", ConsoleColor.Gray);
    }

    /// <summary>给日志加上时间戳，同时写控制台（带颜色）和日志文件。</summary>
    private static void Log(string message, ConsoleColor color = ConsoleColor.Gray)
    {
        string time = DateTime.Now.ToString("HH:mm:ss");
        string line = $"[{time}] {message}";

        lock (_consoleLock)
        {
            ConsoleColor old = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(line);
            Console.ForegroundColor = old;

            try
            {
                _logWriter?.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}");
            }
            catch
            {
                // 日志写失败不影响主流程
            }
        }
    }

    /// <summary>输出一行带颜色的信息，不带时间戳，用于横幅和帮助。</summary>
    private static void WriteLine(string text, ConsoleColor color)
    {
        lock (_consoleLock)
        {
            ConsoleColor old = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(text);
            Console.ForegroundColor = old;
        }
    }

    private static void TrySetUtf8Console()
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch
        {
            // 某些重定向环境下设置编码会失败，忽略即可
        }
    }
}
