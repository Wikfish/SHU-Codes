using System.Collections.Generic;
using System.Text;

namespace Page;

/// <summary>
/// Clock 算法(第二次机会)。
///
/// 每个页框带一个访问位,内存看成一个环形队列,指针从当前位置顺时针扫:
/// 访问位为 1 就清零并往后走,为 0 就直接淘汰。
///
/// 注意指针的移动时机:只在"内存已满、需要淘汰"的时候才移动。
/// 内存还没满时直接把页追加进去,指针原地不动。
/// 这个细节决定了缺页次数能不能对上指导书给的示例。
/// </summary>
internal sealed class ClockAlgorithm : IPageAlgorithm
{
    private readonly int[] _pages;
    private readonly int _frameCount;

    // 内存里的页框列表,顺序就是装入顺序
    private readonly List<(int Page, int RefBit)> _memory = new();

    private int _pointer;

    public ClockAlgorithm(int[] pages, int frameCount)
    {
        _pages = pages;
        _frameCount = frameCount;
    }

    public string Name => "Clock";

    public bool Access(int pageIndex)
    {
        int page = _pages[pageIndex];

        // 命中:把访问位置 1,指针不动
        for (int i = 0; i < _memory.Count; i++)
        {
            if (_memory[i].Page == page)
            {
                _memory[i] = (page, 1);
                return false;
            }
        }

        // 缺页
        if (_memory.Count < _frameCount)
        {
            // 还没满,直接追加,指针不动
            _memory.Add((page, 1));
            return true;
        }

        // 已满,顺时针找第一个访问位为 0 的页框
        while (true)
        {
            if (_memory[_pointer].RefBit == 0)
            {
                _memory[_pointer] = (page, 1);
                _pointer = (_pointer + 1) % _frameCount;
                break;
            }

            // 访问位是 1,给一次"第二次机会":清零,往后走
            _memory[_pointer] = (_memory[_pointer].Page, 0);
            _pointer = (_pointer + 1) % _frameCount;
        }

        return true;
    }

    public string MemoryText()
    {
        var builder = new StringBuilder();

        for (int i = 0; i < _memory.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            builder.Append(_memory[i].Page).Append('(').Append(_memory[i].RefBit).Append(')');
        }

        return builder.ToString();
    }
}
