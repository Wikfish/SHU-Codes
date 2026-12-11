using System;
using System.Collections.Generic;

namespace Page;

internal sealed class LruAlgorithm : IPageAlgorithm
{
    private readonly int[] _pages;
    private readonly int _frameCount;

    private List<int> _memory = new();

    public LruAlgorithm(int[] pages, int frameCount)
    {
        _pages = pages;
        _frameCount = frameCount;
    }

    public string Name => "LRU";

    public bool Access(int pageIndex)
    {
        int page = _pages[pageIndex];

        for(int i=0;i<_memory.Count;i++)
        {
            if (_memory[i] == page)
            {
                _memory.RemoveAt(i);
                _memory.Add(page);
                return false;
            }
        }

        if (_memory.Count < _frameCount)
        {
            _memory.Add(page);
            return true;
        }

        _memory.RemoveAt(0);
        _memory.Add(page);
        return true;
    }

    public string MemoryText()
    {
        return string.Join(',', _memory);
    }
}
