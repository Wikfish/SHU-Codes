using System.Collections.Generic;

namespace Page;

/// <summary>
/// OPT 算法(最佳置换)。
///
/// 缺页且内存已满时,对内存里每个页向后找它"下一次被访问"的位置,
/// 挑那个位置最靠后的淘汰;后面再也不出现的当作无穷远,优先级最高。
///
/// 这是唯一需要看到整个访问序列的算法,所以构造函数把 pages 收下来。
/// 理论上最优,实际系统拿不到未来的序列,只能当基准用。
/// </summary>
internal sealed class OptAlgorithm : IPageAlgorithm
{
    private readonly int[] _pages;
    private readonly int _frameCount;

    private readonly List<int> _memory = new();

    public OptAlgorithm(int[] pages, int frameCount)
    {
        _pages = pages;
        _frameCount = frameCount;
    }

    public string Name => "OPT";

    public bool Access(int pageIndex)
    {
        int page = _pages[pageIndex];

        if (_memory.Contains(page))
        {
            return false;
        }

        // 缺页
        if (_memory.Count < _frameCount)
        {
            _memory.Add(page);
            return true;
        }

        // 已满,找未来最晚才用到(或者再也不用到)的那一页
        int farthest = -1;
        int victim = 0;

        for (int i = 0; i < _memory.Count; i++)
        {
            int nextUse = int.MaxValue;

            for (int k = pageIndex + 1; k < _pages.Length; k++)
            {
                if (_pages[k] == _memory[i])
                {
                    nextUse = k;
                    break;
                }
            }

            if (nextUse > farthest)
            {
                farthest = nextUse;
                victim = i;
            }
        }

        _memory[victim] = page;
        return true;
    }

    public string MemoryText() => string.Join(",", _memory);
}
