using System.Net;
using System.Net.Sockets;
using System.Text;
using NetLab.Shared;

namespace NetLab.UdpServer;

/// <summary>
/// 实验二UDP版服务器。
///
/// UDP没有连接，所以这里没有listen和accept，只有一个收包循环：收到一个数据报就处理一个。
/// 也不能靠连接判断是谁、走没走，所以自己维护两张表：会话表（谁登录了）和重组表（文件收到哪了）。
///
/// 每张表都要有超时淘汰，否则客户端一走了之，表项就永远留在内存里。
/// </summary>
internal static class Program
{
    // 可调参数
    private static int _port = UdpProtocol.DefaultPort;

    private static readonly string ReceivedDir = Path.Combine(AppContext.BaseDirectory, "received");
    private static readonly string LogFile = Path.Combine(AppContext.BaseDirectory, "server.log");

    // 共享状态
    private static readonly object _lock = new();
    private static readonly object _consoleLock = new();
    private static volatile bool _running = true;
    private static UdpClient? _server;
    private static StreamWriter? _logWriter;
    private static readonly CancellationTokenSource _shutdownCts = new();

    // token -> 会话
    private static readonly Dictionary<string, Session> _sessions = new();

    // "来源地址" -> 等口令的用户名（USER和PASS是两个包，中间要记住问的是谁）
    private static readonly Dictionary<string, PendingLogin> _pendingLogins = new();

    // "来源地址" -> 口令错误次数
    private static readonly Dictionary<string, LoginFailure> _loginFailures = new();

    // "token|文件ID" -> 正在重组的文件
    private static readonly Dictionary<string, Transfer> _transfers = new();

    // 统计
    private static int _totalPackets;
    private static int _totalLoginOk;
    private static int _totalLoginFail;
    private static int _totalText;
    private static int _totalFile;
    private static int _totalChunkIn;
    private static int _totalChunkOut;
    private static int _totalReassemblyFail;
    private static long _rxBytes;
    private static long _txBytes;

    private sealed class Session
    {
        public string Token = "";
        public string User = "";
        public IPEndPoint Remote = null!;
        public DateTime LastSeen;
    }

    private sealed class PendingLogin
    {
        public string User = "";
        public DateTime At;
    }

    private sealed class LoginFailure
    {
        public int Count;
        public DateTime At;
    }

    private sealed class Transfer
    {
        public string FileId = "";
        public string Name = "";
        public int Total;
        public readonly Dictionary<int, byte[]> Chunks = new();
        public DateTime LastSeen;
    }

    // 入口
    private static async Task<int> Main(string[] args)
    {
        TrySetUtf8Console();
        if (!TryParseArgs(args)) return 2;

        Directory.CreateDirectory(ReceivedDir);
        try
        {
            _logWriter = new StreamWriter(LogFile, append: true, UdpProtocol.Utf8) { AutoFlush = true };
        }
        catch (Exception ex)
        {
            Log("警告：无法创建日志文件 " + LogFile + "：" + ex.Message, ConsoleColor.Yellow);
        }

        PrintBanner();
        StartConsoleThread();

        try
        {
            _server = new UdpClient(new IPEndPoint(IPAddress.Any, _port));
        }
        catch (Exception ex)
        {
            Log("绑定UDP端口 " + _port + " 失败：" + ex.Message, ConsoleColor.Red);
            Log("（端口被占用时可换一个：NetLab.UdpServer.exe <端口号>）", ConsoleColor.Yellow);
            return 1;
        }

        Log($"服务器已启动，监听 udp 0.0.0.0:{_port}（无连接，一个循环服务所有客户端）", ConsoleColor.Green);
        Log($"收到文件的存放目录：{ReceivedDir}", ConsoleColor.DarkGray);
        Log("输入 HELP 查看服务器控制台命令。", ConsoleColor.DarkGray);
        Console.WriteLine();

        await ReceiveLoopAsync();

        Log("服务器已停止。", ConsoleColor.Green);
        _logWriter?.Dispose();
        return 0;
    }

    private static bool TryParseArgs(string[] args)
    {
        if (args.Length == 0) return true;

        if (!int.TryParse(args[0], out int port) || port < 1024 || port > 65535)
        {
            Console.WriteLine($"端口参数无效：{args[0]}（允许1024~65535）");
            return false;
        }
        _port = port;
        return true;
    }

    // 收包循环
    private static async Task ReceiveLoopAsync()
    {
        while (_running)
        {
            UdpReceiveResult result;

            try
            {
                result = await _server!.ReceiveAsync(_shutdownCts.Token);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                if (!_running) break;
                Log("收包失败：" + ex.Message, ConsoleColor.Red);
                continue;
            }

            Interlocked.Increment(ref _totalPackets);
            Interlocked.Add(ref _rxBytes, result.Buffer.Length);

            try
            {
                await HandleDatagramAsync(result.Buffer, result.RemoteEndPoint);
            }
            catch (Exception ex)
            {
                // 一个畸形报文不能把整个服务器带下去
                Log($"处理报文出错（来自 {result.RemoteEndPoint}）：{ex.GetType().Name} {ex.Message}", ConsoleColor.Red);
            }

            CleanupExpired();
        }
    }

    // 按命令字分发
    private static async Task HandleDatagramAsync(byte[] buffer, IPEndPoint remote)
    {
        string cmd = UdpProtocol.FirstToken(buffer, buffer.Length).ToUpperInvariant();

        switch (cmd)
        {
            case UdpProtocol.CmdUser: await HandleUserAsync(buffer, remote); break;
            case UdpProtocol.CmdPass: await HandlePassAsync(buffer, remote); break;
            case UdpProtocol.CmdText: await HandleTextAsync(buffer, remote); break;
            case UdpProtocol.CmdFile: await HandleFileAsync(buffer, remote); break;
            case UdpProtocol.CmdData: await HandleDataAsync(buffer, remote); break;
            case UdpProtocol.CmdEnd: await HandleEndAsync(buffer, remote); break;
            case UdpProtocol.CmdBye: await HandleByeAsync(buffer, remote); break;
            default:
                Log($"未知报文类型：{cmd}（来自 {remote}）", ConsoleColor.Yellow);
                await SendTextAsync($"{UdpProtocol.ErrPrefix} 未知命令：{cmd}", remote);
                break;
        }
    }

    // 登录第一步：记下这个人报的用户名，等下一个包来对口径
    private static async Task HandleUserAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 2, out _);
        if (f.Length < 2 || f[1].Length == 0)
        {
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 格式错误：应为 USER <用户名>", remote);
            return;
        }

        string key = remote.ToString();
        lock (_lock)
        {
            _pendingLogins[key] = new PendingLogin { User = f[1], At = DateTime.Now };
        }

        Log($"[{remote}] 收到用户名 {f[1]}，等待口令", ConsoleColor.Cyan);
        await SendTextAsync($"{UdpProtocol.OkPrefix} 收到用户 {f[1]}，请输入口令：PASS <口令>", remote);
    }

    // 登录第二步：校验口令，通过就发token
    private static async Task HandlePassAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 2, out _);
        if (f.Length < 2)
        {
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 格式错误：应为 PASS <口令>", remote);
            return;
        }

        string key = remote.ToString();
        string user = "";
        bool locked = false;

        lock (_lock)
        {
            if (_loginFailures.TryGetValue(key, out LoginFailure? fail)
                && fail.Count >= UdpProtocol.MaxLoginFailures)
            {
                locked = true;
            }
            else if (_pendingLogins.Remove(key, out PendingLogin? pending))
            {
                user = pending.User;
            }
        }

        if (locked)
        {
            Interlocked.Increment(ref _totalLoginFail);
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 口令错误次数过多，请稍后再试", remote);
            return;
        }

        if (user.Length == 0)
        {
            // 没报过用户名就来对口令
            Interlocked.Increment(ref _totalLoginFail);
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 请先发送 USER <用户名> 再发口令", remote);
            return;
        }

        if (!Auth.TryLogin(user, f[1]))
        {
            int count;
            lock (_lock)
            {
                if (!_loginFailures.TryGetValue(key, out LoginFailure? fail))
                {
                    fail = new LoginFailure();
                    _loginFailures[key] = fail;
                }
                fail.Count++;
                fail.At = DateTime.Now;
                count = fail.Count;
            }

            Interlocked.Increment(ref _totalLoginFail);
            Log($"[{remote}] 登录失败：用户 {user} 口令错误（第 {count}/{UdpProtocol.MaxLoginFailures} 次）", ConsoleColor.Yellow);
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 用户名或口令错误（第 {count}/{UdpProtocol.MaxLoginFailures} 次）", remote);
            return;
        }

        // 登录成功：发一个token，之后的请求都靠它认人
        string token = Guid.NewGuid().ToString("N")[..8];
        lock (_lock)
        {
            _sessions[token] = new Session { Token = token, User = user, Remote = remote, LastSeen = DateTime.Now };
            _loginFailures.Remove(key);
        }

        Interlocked.Increment(ref _totalLoginOk);
        Log($"[{remote}] 登录成功：{user}，会话token {token}", ConsoleColor.Green);
        await SendTextAsync($"{UdpProtocol.OkPrefix} {token} 登录成功，欢迎 {user}", remote);
    }

    // 文本：一个包进来，一个包出去
    private static async Task HandleTextAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 2, out int offset);
        if (!TryGetSession(f, remote, out Session? session)) return;

        int payloadLen = buffer.Length - offset;
        if (payloadLen <= 0)
        {
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 文本内容为空", remote);
            return;
        }

        byte[] payload = new byte[payloadLen];
        Buffer.BlockCopy(buffer, offset, payload, 0, payloadLen);

        Interlocked.Increment(ref _totalText);
        Log($"[{session!.User}] 收到文本 {payloadLen} 字节：{TextUtil.Preview(payload)}", ConsoleColor.White);

        byte[] reply = UdpProtocol.WithPayload($"{UdpProtocol.EchoText} ", payload, 0, payload.Length);
        await SendDatagramAsync(reply, remote);

        Interlocked.Add(ref _txBytes, reply.Length);
        Log($"[{session.User}] 已回显 {payloadLen} 字节", ConsoleColor.Cyan);
    }

    // 文件传输开始：先登记总片数和文件名
    private static async Task HandleFileAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 5, out _);
        if (f.Length < 5)
        {
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 格式错误：应为 FILE <token> <文件ID> <总片数> <文件名>", remote);
            return;
        }
        if (!TryGetSession(f, remote, out Session? session)) return;

        if (!int.TryParse(f[3], out int total) || total <= 0
            || total > UdpProtocol.MaxFileBytes / UdpProtocol.MaxChunkBytes)
        {
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 总片数非法", remote);
            return;
        }

        string fileName = SafeFileName(Path.GetFileName(f[4]));

        string key = f[1] + "|" + f[2];
        lock (_lock)
        {
            _transfers[key] = new Transfer
            {
                FileId = f[2],
                Name = fileName,
                Total = total,
                LastSeen = DateTime.Now,
            };
        }

        Log($"[{session!.User}] 开始接收「{fileName}」，共 {total} 片", ConsoleColor.White);
        await SendTextAsync($"{UdpProtocol.OkPrefix} 准备接收「{fileName}」{total} 片", remote);
    }

    // 落盘前把Windows不允许的字符换掉，免得文件名非法导致写文件失败
    private static string SafeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name) sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);

        string result = sb.ToString().Trim();
        return result.Length == 0 ? "unnamed.bin" : result;
    }

    // 文件的一片：按序号放进重组表，重复到达的忽略
    private static async Task HandleDataAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 4, out int offset);
        if (!TryGetSession(f, remote, out Session? session)) return;

        if (!int.TryParse(f[3], out int seq) || seq <= 0)
        {
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 分片序号非法", remote);
            return;
        }

        string key = f[1] + "|" + f[2];
        int payloadLen = buffer.Length - offset;
        bool duplicate;

        lock (_lock)
        {
            if (!_transfers.TryGetValue(key, out Transfer? t))
            {
                duplicate = true;   // 没有对应的传输记录，按重复包丢掉
            }
            else
            {
                t.LastSeen = DateTime.Now;
                duplicate = t.Chunks.ContainsKey(seq);
                if (!duplicate)
                {
                    byte[] chunk = new byte[payloadLen];
                    Buffer.BlockCopy(buffer, offset, chunk, 0, payloadLen);
                    t.Chunks[seq] = chunk;
                }
            }
        }

        if (duplicate) return;

        Interlocked.Increment(ref _totalChunkIn);
        Interlocked.Add(ref _rxBytes, payloadLen);
    }

    // 文件传完：检查有没有缺片，齐了就落盘、校验、回显
    private static async Task HandleEndAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 4, out _);
        if (!TryGetSession(f, remote, out Session? session)) return;

        string key = f[1] + "|" + f[2];
        Transfer? transfer;
        int missing;

        lock (_lock)
        {
            transfer = _transfers.TryGetValue(key, out Transfer? t) ? t : null;
            if (transfer is null)
            {
                missing = -1;
            }
            else
            {
                missing = transfer.Total - transfer.Chunks.Count;
            }
        }

        if (transfer is null)
        {
            Interlocked.Increment(ref _totalReassemblyFail);
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 没有对应的传输记录，请重新传", remote);
            return;
        }

        if (missing > 0)
        {
            Interlocked.Increment(ref _totalReassemblyFail);
            Log($"[{session!.User}] 「{transfer.Name}」缺 {missing} 片，放弃本次传输", ConsoleColor.Yellow);
            lock (_lock) { _transfers.Remove(key); }
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 缺 {missing} 片，本次传输作废，请重传", remote);
            return;
        }

        // 按序号拼回整个文件
        var data = new List<byte>(transfer.Total * UdpProtocol.MaxChunkBytes);
        lock (_lock)
        {
            for (int i = 1; i <= transfer.Total; i++)
            {
                if (transfer.Chunks.TryGetValue(i, out byte[]? chunk)) data.AddRange(chunk);
            }
        }

        byte[] content = data.ToArray();
        string savePath = Path.Combine(ReceivedDir, $"{transfer.FileId}_{transfer.Name}");
        await File.WriteAllBytesAsync(savePath, content);

        string hash = TextUtil.Sha256Hex(content);
        bool match = hash.Equals(f[3], StringComparison.OrdinalIgnoreCase);

        Interlocked.Increment(ref _totalFile);
        Log($"[{session!.User}] 收到「{transfer.Name}」{content.Length} 字节，{transfer.Total} 片", ConsoleColor.White);
        Log($"            已保存到 {savePath}", ConsoleColor.DarkGray);
        Log($"            SHA256 = {hash}（客户端报的是 {f[3]}，{(match ? "一致" : "不一致")}）",
            match ? ConsoleColor.DarkGray : ConsoleColor.Yellow);

        if (!match)
        {
            Interlocked.Increment(ref _totalReassemblyFail);
            await SendTextAsync($"{UdpProtocol.ErrPrefix} 校验值不一致，收到 {transfer.Total} 片共 {content.Length} 字节", remote);
            lock (_lock) { _transfers.Remove(key); }
            return;
        }

        await SendTextAsync($"{UdpProtocol.OkPrefix} 收齐 {transfer.Total} 片共 {content.Length} 字节，开始回显", remote);

        // 逐片回显，每片一个数据报
        for (int i = 1; i <= transfer.Total; i++)
        {
            if (!transfer.Chunks.TryGetValue(i, out byte[]? chunk)) continue;

            string header = $"{UdpProtocol.EchoFile} {transfer.FileId} {i}/{transfer.Total} ";
            byte[] packet = UdpProtocol.WithPayload(header, chunk, 0, chunk.Length);
            await SendDatagramAsync(packet, remote);

            Interlocked.Increment(ref _totalChunkOut);
            Interlocked.Add(ref _txBytes, packet.Length);

            // 回显也要给客户端留点缓冲时间，否则本机回环上容易把它自己的接收缓冲挤满
            await Task.Delay(2);
        }

        Log($"[{session.User}] 已回显「{transfer.Name}」{transfer.Total} 片", ConsoleColor.Cyan);
        lock (_lock) { _transfers.Remove(key); }
    }

    private static async Task HandleByeAsync(byte[] buffer, IPEndPoint remote)
    {
        string[] f = UdpProtocol.SplitDatagram(buffer, buffer.Length, 2, out _);
        if (!TryGetSession(f, remote, out Session? session)) return;

        lock (_lock) { _sessions.Remove(f[1]); }
        Log($"[{remote}] 用户 {session!.User} 请求退出（BYE）", ConsoleColor.Cyan);
        await SendTextAsync($"{UdpProtocol.OkPrefix} 再见，{session.User}！", remote);
    }

    // 从token找会话；找不到就回一条错误
    private static bool TryGetSession(string[] fields, IPEndPoint remote, out Session? session)
    {
        session = null;
        if (fields.Length < 2 || fields[1].Length == 0)
        {
            _ = SendTextAsync($"{UdpProtocol.ErrPrefix} 缺少会话token，请先登录", remote);
            return false;
        }

        lock (_lock)
        {
            if (!_sessions.TryGetValue(fields[1], out Session? s))
            {
                _ = SendTextAsync($"{UdpProtocol.ErrPrefix} 会话无效或已过期，请重新登录", remote);
                return false;
            }

            s.LastSeen = DateTime.Now;
            s.Remote = remote;
            session = s;
            return true;
        }
    }

    private static async Task SendTextAsync(string text, IPEndPoint remote)
    {
        byte[] data = UdpProtocol.Text(text);
        await SendDatagramAsync(data, remote);
    }

    private static async Task SendDatagramAsync(byte[] data, IPEndPoint remote)
    {
        if (_server is null) return;
        try
        {
            await _server.SendAsync(data, data.Length, remote);
        }
        catch (Exception ex)
        {
            // 对端已经走了（ICMP不可达）也会走到这里，不必当成致命错误
            Log($"向 {remote} 发送失败：{ex.Message}", ConsoleColor.Yellow);
        }
    }

    // 超时清理：会话、半登录、失败计数、重组中的文件
    private static void CleanupExpired()
    {
        DateTime now = DateTime.Now;
        List<string> expiredSessions = new();
        List<string> expiredTransfers = new();
        List<string> expiredPending = new();
        List<string> expiredFailures = new();

        lock (_lock)
        {
            foreach (var kv in _sessions)
                if ((now - kv.Value.LastSeen).TotalMilliseconds > UdpProtocol.SessionTimeoutMs) expiredSessions.Add(kv.Key);

            foreach (var kv in _transfers)
                if ((now - kv.Value.LastSeen).TotalMilliseconds > UdpProtocol.TransferTimeoutMs) expiredTransfers.Add(kv.Key);

            foreach (var kv in _pendingLogins)
                if ((now - kv.Value.At).TotalMilliseconds > UdpProtocol.IoTimeoutMs * 10) expiredPending.Add(kv.Key);

            foreach (var kv in _loginFailures)
                if ((now - kv.Value.At).TotalMilliseconds > UdpProtocol.SessionTimeoutMs) expiredFailures.Add(kv.Key);

            foreach (string k in expiredSessions)
            {
                Log($"[{_sessions[k].Remote}] 会话 {k} 超时，已删除（用户 {_sessions[k].User}）", ConsoleColor.DarkGray);
                _sessions.Remove(k);
            }
            foreach (string k in expiredTransfers) _transfers.Remove(k);
            foreach (string k in expiredPending) _pendingLogins.Remove(k);
            foreach (string k in expiredFailures) _loginFailures.Remove(k);
        }
    }

    // 控制台命令线程
    private static void StartConsoleThread()
    {
        var thread = new Thread(ConsoleCommandLoop) { IsBackground = true, Name = "console-cmd" };
        thread.Start();
    }

    private static void ConsoleCommandLoop()
    {
        while (_running)
        {
            string? line;
            try { line = Console.ReadLine(); }
            catch { return; }
            if (line is null) return;

            line = line.Trim();
            if (line.Length == 0) continue;

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (parts[0].ToUpperInvariant())
            {
                case "HELP":
                case "?": PrintHelp(); break;
                case "LIST": ShowSessions(); break;
                case "STATS": ShowStats(); break;
                case "KICK": KickSession(parts.Length > 1 ? parts[1] : ""); break;
                case "EXIT":
                case "QUIT": RequestShutdown(); return;
                default: Log("未知命令：" + parts[0] + "（输入 HELP 查看可用命令）", ConsoleColor.Yellow); break;
            }
        }
    }

    private static void ShowSessions()
    {
        List<Session> list;
        lock (_lock) list = _sessions.Values.OrderBy(s => s.Token).ToList();

        if (list.Count == 0)
        {
            Log("当前没有活动会话（UDP没有连接，会话靠token和超时维持）。", ConsoleColor.Cyan);
            return;
        }

        Log($"当前共有 {list.Count} 个会话：", ConsoleColor.Cyan);
        for (int i = 0; i < list.Count; i++)
        {
            Session s = list[i];
            int seconds = (int)(DateTime.Now - s.LastSeen).TotalSeconds;
            Log($"  {i + 1}. token {s.Token}  用户 {s.User}  来源 {s.Remote}  最后活动 {seconds} 秒前", ConsoleColor.Cyan);
        }
    }

    private static void ShowStats()
    {
        Log($"累计报文 {_totalPackets} 个；登录成功 {_totalLoginOk} 次、失败 {_totalLoginFail} 次；"
            + $"文本 {_totalText} 条、文件 {_totalFile} 个；收片 {_totalChunkIn}、回显片 {_totalChunkOut}；"
            + $"重组失败 {_totalReassemblyFail} 次；收 {_rxBytes} 字节、发 {_txBytes} 字节。", ConsoleColor.Cyan);
    }

    private static void KickSession(string indexText)
    {
        List<Session> list;
        lock (_lock) list = _sessions.Values.OrderBy(s => s.Token).ToList();

        if (list.Count == 0)
        {
            Log("当前没有会话，无需 KICK。", ConsoleColor.Yellow);
            return;
        }

        int index = 1;
        if (indexText.Length > 0 && !int.TryParse(indexText, out index))
        {
            Log("用法：KICK <列表中的序号>，序号用 LIST 查看。", ConsoleColor.Yellow);
            return;
        }
        if (index < 1 || index > list.Count)
        {
            Log($"序号超出范围，当前共 {list.Count} 个会话。", ConsoleColor.Yellow);
            return;
        }

        Session target = list[index - 1];
        lock (_lock) { _sessions.Remove(target.Token); }

        Log($"已删除会话 {target.Token}（用户 {target.User}，来源 {target.Remote}）", ConsoleColor.Yellow);
        _ = SendTextAsync($"{UdpProtocol.ErrPrefix} 你已被服务器端强制断开，请重新登录", target.Remote);
    }

    private static void RequestShutdown()
    {
        if (!_running) return;
        _running = false;

        Log("收到 EXIT 指令，正在关闭服务器...", ConsoleColor.Yellow);

        try { _shutdownCts.Cancel(); } catch { }
        try { _server?.Close(); } catch { }

        lock (_lock)
        {
            _sessions.Clear();
            _transfers.Clear();
            _pendingLogins.Clear();
            _loginFailures.Clear();
        }
    }

    // 输出辅助
    private static void PrintBanner()
    {
        WriteLine("=======================================================", ConsoleColor.DarkCyan);
        WriteLine("  计算机网络实验二 · Socket 通信实验", ConsoleColor.DarkCyan);
        WriteLine("  UDP 版本 —— 服务器（无连接）", ConsoleColor.DarkCyan);
        WriteLine("=======================================================", ConsoleColor.DarkCyan);
        WriteLine("  已登记账号（实验用，口令明文）：", ConsoleColor.Gray);
        foreach (var kv in Auth.Accounts)
            WriteLine($"    {kv.Key,-8} / {kv.Value}", ConsoleColor.Gray);
        WriteLine("  用法：NetLab.UdpServer.exe [端口，默认 8888]", ConsoleColor.Gray);
        WriteLine("  说明：登录后服务器下发 token，后续请求都要带上它。", ConsoleColor.Gray);
        WriteLine("=======================================================", ConsoleColor.DarkCyan);
        Console.WriteLine();
    }

    private static void PrintHelp()
    {
        WriteLine("服务器控制台命令：", ConsoleColor.Cyan);
        WriteLine("  LIST      查看活动会话（token、用户名、来源、最后活动时间）", ConsoleColor.Gray);
        WriteLine("  STATS     查看累计报文数、登录次数、收发字节数等统计", ConsoleColor.Gray);
        WriteLine("  KICK n    删除第n个会话并通知该客户端（对应实验要求「服务器可控制关闭连接」）", ConsoleColor.Gray);
        WriteLine("  EXIT      关闭服务器并退出（对应实验要求「服务器程序可控制退出」）", ConsoleColor.Gray);
        WriteLine("  HELP      显示本帮助", ConsoleColor.Gray);
    }

    private static void Log(string message, ConsoleColor color = ConsoleColor.Gray)
    {
        string time = DateTime.Now.ToString("HH:mm:ss");

        lock (_consoleLock)
        {
            ConsoleColor old = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine($"[{time}] {message}");
            Console.ForegroundColor = old;

            try { _logWriter?.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}"); }
            catch { }
        }
    }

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
        try { Console.OutputEncoding = Encoding.UTF8; }
        catch { }
    }
}
