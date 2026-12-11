using System.Collections.Generic;

namespace Page;

internal sealed class FifoAlgorithm : IPageAlgorithm
{
    private readonly int[] _pages;
    private readonly int _frameCount;
    private int _nextVictim = 0;

    private readonly List<int> _memory = new();

    public FifoAlgorithm(int[] pages, int frameCount)
    {
        _pages = pages;
        _frameCount = frameCount;
    }

    public string Name => "FIFO";

    public bool Access(int pageIndex)
    {
        int page = _pages[pageIndex];
        for (int i = 0; i < _memory.Count; i++)
        {
            if ( _memory[i] == page)
                return false;
        }

        if ( _memory.Count < _frameCount )
        {
            _memory.Add(page);
            return true;
        }

        _memory[_nextVictim] = page;
        _nextVictim = (_nextVictim + 1) % _frameCount;
        return true;
    }

    public string MemoryText()
    {
        return string.Join(',', _memory);
    }
}
