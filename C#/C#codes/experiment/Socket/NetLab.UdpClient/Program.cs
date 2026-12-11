using System.Net;
using System.Net.Sockets;
using System.Text;
using NetLab.Shared;
using SocketUdp = System.Net.Sockets.UdpClient;

namespace NetLab.UdpClient;

/// <summary>
/// 实验二UDP版客户端。
///
/// 和TCP版相比少了很多东西：没有connect建立连接，没有流对象，也没有粘包问题，
/// 一个数据报就是一条报文。麻烦的是文件要自己切片，服务器收到哪一片也只能靠结束时报一次。
///
/// 这里用Connect把服务器地址记在socket上，之后收发都不用再带地址。
/// </summary>
internal static class Program
{
    private static SocketUdp? _udp;
    private static string _token = "";

    private static async Task<int> Main(string[] args)
    {
        TrySetUtf8Console();

        string host = args.Length > 0 ? args[0] : UdpProtocol.DefaultHost;
        int port = UdpProtocol.DefaultPort;
        if (args.Length > 1 && (!int.TryParse(args[1], out port) || port < 1 || port > 65535))
        {
            Console.WriteLine($"端口参数无效：{args[1]}");
            return 2;
        }

        PrintBanner(host, port);

        _udp = new SocketUdp();
        try
        {
            _udp.Connect(host, port);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"解析服务器地址失败：{ex.Message}");
            return 1;
        }

        Console.WriteLine($"已设置服务器 {_udp.Client.RemoteEndPoint}");
        Console.WriteLine();

        if (!await LoginAsync())
        {
            Console.WriteLine("登录未成功，程序退出。");
            _udp.Close();
            return 3;
        }

        Console.WriteLine();
        PrintHelp();

        await CommandLoopAsync();

        _udp.Close();
        Console.WriteLine("已退出。");
        return 0;
    }

    // 登录：两个包，第二个包的回包里带token
    private static async Task<bool> LoginAsync()
    {
        Console.WriteLine("-- 登录 --");

        for (int attempt = 1; attempt <= UdpProtocol.MaxLoginFailures + 1; attempt++)
        {
            Console.Write("用户名：");
            string? user = Console.ReadLine();
            if (user is null) return false;
            user = user.Trim();
            if (user.Length == 0) continue;

            await SendLineAsync($"{UdpProtocol.CmdUser} {user}");
            string? reply = await ReceiveLineAsync(UdpProtocol.IoTimeoutMs);
            if (reply is null)
            {
                Console.WriteLine("服务器没有回应（UDP不保证送达，可以再试一次）。");
                return false;
            }

            if (reply.StartsWith(UdpProtocol.ErrPrefix))
            {
                Console.WriteLine("服务器：" + reply);
                continue;
            }

            Console.Write("口　令：");
            string password = ReadPassword();
            if (password.Length == 0) continue;

            await SendLineAsync($"{UdpProtocol.CmdPass} {password}");
            string? reply2 = await ReceiveLineAsync(UdpProtocol.IoTimeoutMs);
            if (reply2 is null)
            {
                Console.WriteLine("服务器没有回应。");
                return false;
            }

            Console.WriteLine("服务器：" + reply2);

            if (reply2.StartsWith(UdpProtocol.OkPrefix))
            {
                // +OK <token> 登录成功，欢迎 xxx
                string[] parts = reply2.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2) _token = parts[1];
                return _token.Length > 0;
            }

            if (reply2.Contains("错误次数过多")) return false;
        }

        return false;
    }

    private static async Task CommandLoopAsync()
    {
        while (true)
        {
            Console.Write("> ");
            string? line = Console.ReadLine();
            if (line is null) break;

            line = line.Trim();
            if (line.Length == 0) continue;

            if (!line.StartsWith('/'))
            {
                await SendTextAsync(line);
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
                    else await SendTextAsync(arg);
                    break;

                case "/file":
                case "/f":
                    if (arg.Length == 0) Console.WriteLine("用法：/file <本地文件路径>");
                    else await SendFileAsync(arg);
                    break;

                case "/bye":
                case "/quit":
                case "/exit":
                {
                    await SendLineAsync($"{UdpProtocol.CmdBye} {_token}");
                    string? reply = await ReceiveLineAsync(UdpProtocol.IoTimeoutMs);
                    if (reply is not null) Console.WriteLine("服务器：" + reply);
                    return;
                }

                default:
                    Console.WriteLine($"未知命令：{cmd}（输入 /help 查看帮助）");
                    break;
            }
        }
    }

    // 文本：一个包发出去，一个包收回来
    private static async Task SendTextAsync(string text)
    {
        byte[] payload = UdpProtocol.Utf8.GetBytes(text);
        if (payload.Length > UdpProtocol.MaxChunkBytes)
        {
            Console.WriteLine($"文本太长：{payload.Length} 字节，单个数据报最多 {UdpProtocol.MaxChunkBytes} 字节。");
            return;
        }

        byte[] packet = UdpProtocol.WithPayload($"{UdpProtocol.CmdText} {_token} ", payload, 0, payload.Length);
        await _udp!.SendAsync(packet, packet.Length);
        Console.WriteLine($"已发送文本 {payload.Length} 字节，等待服务器回显 ...");

        byte[]? reply = await ReceiveDatagramAsync(UdpProtocol.IoTimeoutMs);
        if (reply is null)
        {
            Console.WriteLine("等待回显超时。UDP不保证送达，可以再发一次。");
            return;
        }

        string first = UdpProtocol.FirstToken(reply, reply.Length);
        if (first == UdpProtocol.ErrPrefix)
        {
            Console.WriteLine("服务器：" + UdpProtocol.Utf8.GetString(reply));
            return;
        }

        // 回显报文是 +ECHO T 加数据体，数据体可能是任意字节，所以按字节切而不是按字符串切
        string[] fields = UdpProtocol.SplitDatagram(reply, reply.Length, 2, out int offset);
        if (fields.Length < 2 || fields[1] != "T")
        {
            Console.WriteLine("收到无法识别的应答：" + UdpProtocol.Utf8.GetString(reply));
            return;
        }

        byte[] echoBytes = new byte[reply.Length - offset];
        Buffer.BlockCopy(reply, offset, echoBytes, 0, echoBytes.Length);

        Console.WriteLine($"收到回显：{echoBytes.Length} 字节");
        Console.WriteLine($"  内容：{TextUtil.Preview(echoBytes, 200)}");
        Verify(payload, echoBytes, "文本");
    }

    // 文件：分片发出，报完校验值后收服务器分片回显
    private static async Task SendFileAsync(string path)
    {
        path = path.Trim().Trim('"');

        if (!File.Exists(path))
        {
            Console.WriteLine($"找不到文件：{path}");
            return;
        }

        var info = new FileInfo(path);
        if (info.Length > UdpProtocol.MaxFileBytes)
        {
            Console.WriteLine($"文件太大：{info.Length} 字节，上限 {UdpProtocol.MaxFileBytes} 字节。");
            return;
        }
        if (info.Length == 0)
        {
            Console.WriteLine("空文件暂不支持传输。");
            return;
        }

        byte[] data = await File.ReadAllBytesAsync(path);
        string name = info.Name.Replace(' ', '_');
        string fileId = Guid.NewGuid().ToString("N")[..6];
        int total = (data.Length + UdpProtocol.MaxChunkBytes - 1) / UdpProtocol.MaxChunkBytes;
        string hash = TextUtil.Sha256Hex(data);

        await SendLineAsync($"{UdpProtocol.CmdFile} {_token} {fileId} {total} {name}");
        string? reply = await ReceiveLineAsync(UdpProtocol.IoTimeoutMs);
        if (reply is null || reply.StartsWith(UdpProtocol.ErrPrefix))
        {
            Console.WriteLine("服务器拒绝： " + (reply ?? "无应答"));
            return;
        }

        // 逐片发送，每片一个数据报
        int offset = 0;
        int seq = 1;
        while (offset < data.Length)
        {
            int count = Math.Min(UdpProtocol.MaxChunkBytes, data.Length - offset);
            byte[] packet = UdpProtocol.WithPayload($"{UdpProtocol.CmdData} {_token} {fileId} {seq} ",
                data, offset, count);
            await _udp!.SendAsync(packet, packet.Length);

            offset += count;
            seq++;
            Console.Write($"\r发送进度 {offset * 100 / data.Length,3}%  （{offset}/{data.Length} 字节，{seq - 1}/{total} 片）");
        }
        Console.WriteLine();

        // 报校验值，顺便让服务器检查有没有缺片
        await SendLineAsync($"{UdpProtocol.CmdEnd} {_token} {fileId} {hash}");
        string? endReply = await ReceiveLineAsync(UdpProtocol.IoTimeoutMs * 2);
        if (endReply is null)
        {
            Console.WriteLine("等待服务器确认超时。");
            return;
        }
        Console.WriteLine("服务器：" + endReply);

        if (endReply.StartsWith(UdpProtocol.ErrPrefix))
        {
            Console.WriteLine("本次传输中止。");
            return;
        }

        // 收集服务器分片回显，按序号拼回来
        var echoed = new Dictionary<int, byte[]>();
        int expected = total;
        DateTime deadline = DateTime.Now.AddMilliseconds(UdpProtocol.IoTimeoutMs * 4);

        while (echoed.Count < expected && DateTime.Now < deadline)
        {
            byte[]? packet = await ReceiveDatagramAsync(UdpProtocol.IoTimeoutMs);
            if (packet is null) break;

            // 回显片格式是 +ECHO F <文件ID> <序号>/<总片数> 加数据体
            string[] fields = UdpProtocol.SplitDatagram(packet, packet.Length, 4, out int payloadOffset);
            if (fields.Length < 4 || fields[0] != "+ECHO" || fields[1] != "F")
            {
                Console.WriteLine("回显期间收到其他报文：" + UdpProtocol.Utf8.GetString(packet));
                continue;
            }

            int slash = fields[3].IndexOf('/');
            if (slash <= 0 || !int.TryParse(fields[3][..slash], out int index)) continue;

            byte[] chunk = new byte[packet.Length - payloadOffset];
            Buffer.BlockCopy(packet, payloadOffset, chunk, 0, chunk.Length);

            echoed[index] = chunk;
            Console.Write($"\r接收回显 {echoed.Count * 100 / expected,3}%  （{echoed.Count}/{expected} 片）");
        }
        Console.WriteLine();

        if (echoed.Count < expected)
        {
            Console.WriteLine($"回显不完整：只收到 {echoed.Count}/{expected} 片。UDP不保证送达，这里不做重传。");
            return;
        }

        var rebuilt = new List<byte>(data.Length);
        for (int i = 1; i <= expected; i++) rebuilt.AddRange(echoed[i]);
        byte[] echoData = rebuilt.ToArray();

        Console.WriteLine($"回显完成：{echoData.Length} 字节");
        Verify(data, echoData, "文件");
    }

    // 用SHA256对比发出去的和回显回来的
    private static void Verify(byte[] sent, byte[] echoed, string kind)
    {
        string sentHash = TextUtil.Sha256Hex(sent);
        string echoHash = TextUtil.Sha256Hex(echoed);
        bool same = sentHash == echoHash;

        Console.WriteLine($"  校验：发送 {sent.Length} 字节 / 回显 {echoed.Length} 字节 / SHA256 {(same ? "一致 ✓" : "不一致 ✗")}");
        if (kind == "文件")
        {
            Console.WriteLine($"  发送端 SHA256 = {sentHash}");
            Console.WriteLine($"  回显端 SHA256 = {echoHash}");
        }
    }

    // 收发辅助：只发一个数据报，或者等一个数据报
    private static async Task SendLineAsync(string line)
    {
        byte[] data = UdpProtocol.Text(line);
        await _udp!.SendAsync(data, data.Length);
    }

    private static async Task<string?> ReceiveLineAsync(int timeoutMs)
    {
        byte[]? data = await ReceiveDatagramAsync(timeoutMs);
        return data is null ? null : UdpProtocol.Utf8.GetString(data);
    }

    private static async Task<byte[]?> ReceiveDatagramAsync(int timeoutMs)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            UdpReceiveResult result = await _udp!.ReceiveAsync(cts.Token);
            return result.Buffer;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (SocketException)
        {
            // 对端不可达时Windows会回一个ICMP错误，这里也当没收到处理
            return null;
        }
    }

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

            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); break; }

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

    private static void PrintBanner(string host, int port)
    {
        Console.WriteLine("=======================================================");
        Console.WriteLine("  计算机网络实验二 · Socket 通信实验");
        Console.WriteLine("  UDP 版本 —— 客户端");
        Console.WriteLine("=======================================================");
        Console.WriteLine($"  目标服务器：{host}:{port}");
        Console.WriteLine("  用法：NetLab.UdpClient.exe [服务器IP] [端口]");
        Console.WriteLine("  已登记账号：alice/123456、bob/abc123、carol/pw2024");
        Console.WriteLine("=======================================================");
        Console.WriteLine();
    }

    private static void PrintHelp()
    {
        Console.WriteLine("可用命令：");
        Console.WriteLine("  /text <文本>      发送一段文本（一个数据报）");
        Console.WriteLine("  /file <文件路径>  分片发送一个文件，服务器收齐后分片回显");
        Console.WriteLine("  （直接输入一行文字、不以 / 开头，等同于 /text）");
        Console.WriteLine("  /help             显示本帮助");
        Console.WriteLine("  /bye              退出");
        Console.WriteLine();
    }

    private static void TrySetUtf8Console()
    {
        try { Console.OutputEncoding = Encoding.UTF8; }
        catch { }
    }
}
