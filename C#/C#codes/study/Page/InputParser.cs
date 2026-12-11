using System;
using System.IO;

namespace Page;

/// <summary>一次输入的完整内容:页面访问序列 + 物理页框数。已经给你了,不用改。</summary>
internal sealed class PageTrace
{
    public PageTrace(int[] pages, int frameCount)
    {
        Pages = pages;
        FrameCount = frameCount;
    }

    public int[] Pages { get; }

    public int FrameCount { get; }
}

internal static class InputParser
{
    internal static bool TryParseInts(string text, out int[] result)
    {
        result = Array.Empty<int>();

        var tokens = text.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            result = Array.Empty<int>();
            return true;
        }

        var parsed = new int[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            if (!int.TryParse(tokens[i], out parsed[i]))
                return false;
        }

        result = parsed;
        return true;
    }
    public static PageTrace Parse(string[] lines)
    {
        if (lines.Length == 0)
        {
            throw new InvalidDataException("输入文件为空");
        }
        int[] pages = Array.Empty<int>();
        int frameCount = -1;
        bool pageFound = false;
        bool pageLegal = true;

        foreach (string line in lines)
        {
            if (!pageFound)
            {
                int cut = line.IndexOf("PAGES:", StringComparison.OrdinalIgnoreCase);
                if (cut >= 0)
                {
                    int start = cut + "PAGES:".Length;
                    if (TryParseInts(line[start..].Trim(), out int[] parsedPages))
                    {
                        pages = parsedPages;
                        pageFound = true;
                    }
                    else
                    {
                        pageFound = true;
                        pageLegal = false;
                    }
                        
                }
            }

            if (frameCount <= 0)
            {
                int cut = line.IndexOf("FRAMES:", StringComparison.OrdinalIgnoreCase);
                if (cut >= 0)
                {
                    int start = cut + "FRAMES:".Length;
                    if (TryParseInts(line[start..].Trim(), out int[] parsedFrames))
                    {
                        for (int i = 0; i < parsedFrames.Length; i++)
                        {
                            if (parsedFrames[i] <= 0) continue;
                            frameCount = parsedFrames[i];
                            break;
                        }
                    }
                }
            }
        }
        if(!pageFound)
        {
            throw new InvalidDataException("未找到页面访问序列");
        }

        if(!pageLegal)
        {
            throw new InvalidDataException("页面访问序列中有非整数");
        }

        if (frameCount <= 0)
        {
            throw new InvalidDataException("页框数不足1");
        }
        return new PageTrace(pages, frameCount);
    }
}
