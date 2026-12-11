namespace NetLab.Shared;

/// <summary>
/// 按协议帧读写TCP连接的封装。
///
/// 直接对NetworkStream调Read有两个麻烦：一是可能只读到半行命令，
/// 二是有可能一次读到上一条命令的尾巴和下一条命令的开头。
/// 这个类内部留了一块缓冲区接住多读到的字节，读到\r\n才算一行，
/// 剩下的留给下一次读，数据体再按长度精确取出，这样就不会错位。
/// </summary>
public sealed class FramedStream : IDisposable
{
    /// <summary>底层流（TCP时就是NetworkStream）。</summary>
    private readonly Stream _stream;

    /// <summary>内部接收缓冲区：从网卡多读到的字节先放在这里，避免丢失。</summary>
    private readonly byte[] _buffer = new byte[8192];

    /// <summary>缓冲区中下一个待取字节的下标。</summary>
    private int _bufferPos;

    /// <summary>缓冲区中有效字节的总数。</summary>
    private int _bufferLen;

    public FramedStream(Stream stream) => _stream = stream;

    // 读

    /// <summary>
    /// 读一整行（不含结尾的\r\n）。
    /// 对端正常关闭时返回null；读到\r\n之前连接就断了则抛IOException。
    /// </summary>
    public async Task<string?> ReadLineAsync(CancellationToken ct = default)
    {
        var bytes = new List<byte>(128);

        while (true)
        {
            int b = await ReadByteAsync(ct);

            if (b < 0)
            {
                // 对端关闭了连接
                if (bytes.Count == 0) return null;
                throw new IOException("连接在命令行结束前被关闭（收到不完整的命令）。");
            }

            if (b == '\n')
            {
                // 去掉结尾的\r
                if (bytes.Count > 0 && bytes[^1] == '\r') bytes.RemoveAt(bytes.Count - 1);
                return Protocol.Utf8.GetString(bytes.ToArray());
            }

            bytes.Add((byte)b);
            if (bytes.Count > Protocol.MaxLineBytes)
                throw new IOException($"单行命令超过上限 {Protocol.MaxLineBytes} 字节，疑似协议错乱，断开连接。");
        }
    }

    /// <summary>
    /// 精确读取count个字节，不多不少。
    /// 一次Read不保证读满，所以要循环读，已经存在缓冲区里的部分先扣掉。
    /// </summary>
    public async Task<byte[]> ReadExactAsync(int count, CancellationToken ct = default)
    {
        if (count < 0 || count > Protocol.MaxPayloadBytes)
            throw new IOException($"数据长度 {count} 非法（上限 {Protocol.MaxPayloadBytes} 字节）。");

        var result = new byte[count];
        int got = 0;

        // 先看内部缓冲区里有没有上次多读的字节
        while (got < count && _bufferPos < _bufferLen)
            result[got++] = _buffer[_bufferPos++];

        // 剩下的再从流里读，直到读满
        while (got < count)
        {
            int n = await _stream.ReadAsync(result.AsMemory(got, count - got), ct);
            if (n <= 0)
                throw new IOException($"数据未接收完整：期望 {count} 字节，实际 {got} 字节，连接已关闭。");
            got += n;
        }

        return result;
    }

    /// <summary>读1个字节：优先从内部缓冲区取，缓冲区空了才真正去读网卡。</summary>
    private async Task<int> ReadByteAsync(CancellationToken ct)
    {
        if (_bufferPos >= _bufferLen)
        {
            _bufferLen = await _stream.ReadAsync(_buffer.AsMemory(0, _buffer.Length), ct);
            _bufferPos = 0;
            if (_bufferLen == 0) return -1; // 对端关闭
        }
        return _buffer[_bufferPos++];
    }

    // 写

    /// <summary>写一整行命令（自动补\r\n）。</summary>
    public async Task WriteLineAsync(string line, CancellationToken ct = default)
    {
        byte[] bytes = Protocol.Utf8.GetBytes(line + Protocol.NewLine);
        await _stream.WriteAsync(bytes.AsMemory(0, bytes.Length), ct);
        await _stream.FlushAsync(ct);
    }

    /// <summary>
    /// 写原始字节（数据体）。分块调用可以显示发送进度，也能避免一次Write就要了太多内存。
    /// </summary>
    public async Task WriteRawAsync(byte[] data, int offset, int count, CancellationToken ct = default)
    {
        await _stream.WriteAsync(data.AsMemory(offset, count), ct);
        await _stream.FlushAsync(ct);
    }

    public void Dispose() => _stream.Dispose();
}
