namespace Page;

/// <summary>
/// 四种置换算法共用的契约。
///
/// Simulator 负责遍历序列、打印过程、统计缺页;
/// 算法只负责自己那份内存状态和淘汰逻辑。
/// </summary>
internal interface IPageAlgorithm
{
    /// <summary>算法名,出现在标题和对比表里。</summary>
    string Name { get; }

    /// <summary>
    /// 处理第 pageIndex 次访问,返回是否发生缺页。
    /// 缺页计数由 Simulator 累加,这里只报告结果。
    /// </summary>
    bool Access(int pageIndex);

    /// <summary>
    /// 当前内存状态,不含方括号。
    /// 一般的算法是 "7,0,1";Clock 要带上访问位,写成 "7(1),0(0),1(1)"。
    /// </summary>
    string MemoryText();
}
