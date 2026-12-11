using System;
using System.Collections;               // 仅 BitArray 需要;用 bool[] 时可以删掉
using System.Collections.Generic;

namespace PrimeSieve;

/// <summary>
/// 单独一层筛完之后的信息,供详细模式打印或测试断言使用。
/// <c>readonly record struct</c>:值类型,自动生成构造函数、
/// 相等性比较和可读的 ToString。
/// </summary>
internal readonly record struct LevelInfo(
    int Level,
    int Bound,
    int SievePrimeCount,
    int PrimeCount,
    bool FromBase);

/// <summary>
/// 多级递归筛。
///
/// 核心思路:普通埃氏筛需要「小于等于 √N 的所有素数」当筛子。
/// 这里不硬编码这张表,而是用同一套筛选逻辑把筛子素数也算出来,
/// 一路向上收窄,直到上界小到素数可以直接写出来(2,3,5,7,11,13)。
/// </summary>
internal static class Primes
{
    /// <summary>
    /// 硬编码的基素数。最内层上界不超过 <see cref="BaseLimit"/>,所以覆盖到 13 就够。
    /// </summary>
    public static readonly int[] BasePrimes = { 2, 3, 5, 7, 11, 13 };

    /// <summary>
    /// 基素数能覆盖的上界。2,3,5,7,11,13 之后下一个素数是 17,
    /// 所以「上界不超过 16」时,该范围内所有素数都在 <see cref="BasePrimes"/> 里。
    /// </summary>
    public const int BaseLimit = 16;

    /// <summary>
    /// 完整流程:先自顶向下算界,再自底向上逐层筛,返回 ≤ n 的全部素数。
    /// </summary>
    /// <param name="onLevel">
    /// 可选回调,每完成一层调用一次。<c>null</c> 表示不需要中间信息。
    /// 传方法组或 lambda 都可以。
    /// </param>
    public static List<int> Sieve(int n, Action<LevelInfo>? onLevel = null)
    {
        int[] bounds = BuildBoundLadder(n, BaseLimit);

        // 最内层特殊处理:上界已不超过 16,直接从硬编码表过滤,不需要筛
        int innermostBound = bounds[^1];        // ^1 = 倒数第一个元素
        var primes = new List<int>();
        foreach (int p in BasePrimes)
        {
            if (p <= innermostBound)
            {
                primes.Add(p);
            }
        }

        onLevel?.Invoke(new LevelInfo(bounds.Length - 1, innermostBound, 0, primes.Count, FromBase: true));

        // 自底向上。注意只保留当前这层的素数表,不必把每层结果都存下来。
        for (int level = bounds.Length - 2; level >= 0; level--)
        {
            int sievePrimeCount = primes.Count;
            primes = SieveLevel(bounds[level], primes);
            onLevel?.Invoke(new LevelInfo(level, bounds[level], sievePrimeCount, primes.Count, FromBase: false));
        }

        return primes;
    }

    /// <summary>
    /// 整数平方根(向下取整),即 ⌊√n⌋。
    /// </summary>
    /// <remarks>
    /// 不能直接用 <c>(int)Math.Sqrt(n)</c>:double 只有 53 位有效位,
    /// 大数上转换结果可能差 1。所以先取近似值,再做双向校正。
    /// </remarks>
    public static int IntegerSqrt(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);

        if (n < 2)
        {
            return n;   // 0 → 0,1 → 1
        }

        int root = (int)Math.Sqrt(n);

        // 校正。注意 (long) 强转:root+1 的平方可能超出 int 范围。
        while (root > 0 && (long)root * root > n)
        {
            root--;
        }

        while ((long)(root + 1) * (root + 1) <= n)
        {
            root++;
        }

        return root;
    }

    /// <summary>
    /// 第一段:自顶向下算出上界的阶梯。
    /// </summary>
    /// <example>
    /// n = 1_000_000 时得到 [1000000, 1000, 31, 5]:
    /// √1000000 = 1000,√1000 = 31,√31 = 5,而 5 ≤ 16 遂终止。
    /// </example>
    public static int[] BuildBoundLadder(int n, int baseLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);

        var bounds = new List<int> { n };
        int current = n;

        // 每次开方严格变小,而循环条件要求 current > baseLimit ≥ 0,所以必然终止
        while (current > baseLimit)
        {
            current = IntegerSqrt(current);
            bounds.Add(current);
        }

        return bounds.ToArray();
    }

    /// <summary>
    /// 第二段:筛选单层。bound 是这一层的上界,sievePrimes 是来自下一层的筛子素数。
    /// </summary>
    /// <remarks>
    /// 内部只保存奇数 3,5,7,...,因此内存减半。
    /// 下标 i 对应的数值是 3 + 2i:第 0 格装 3,第 1 格装 5,依此类推。
    /// </remarks>
    public static List<int> SieveLevel(int bound, IReadOnlyList<int> sievePrimes)
    {
        ArgumentNullException.ThrowIfNull(sievePrimes);

        var primes = new List<int>();

        if (bound < 2)
        {
            return primes;
        }

        primes.Add(2);      // 2 是偶数,不在奇数表里,手工补上
        if (bound < 3)
        {
            return primes;
        }

        // 表长:奇数 3,5,...,≤ bound 一共多少个
        int count = (bound - 1) / 2;

        // false = 没被划掉 = 素数候选。默认值恰好就是我们要的语义。
        // 当前:bool[](每元素 1 字节,访问快)
        // 对照:BitArray(每元素 1 bit,省 8 倍内存,但每次读写要走位运算)
        //       换成它就改下一行为:var composite = new BitArray(count);
        var composite = new bool[count];

        foreach (int p in sievePrimes)
        {
            if (p == 2)
            {
                continue;   // 偶数不在表里,2 无从标记
            }

            long square = (long)p * p;
            if (square > bound)
            {
                break;      // 筛子素数升序排列,后面只会更大,全都不用划
            }

            // 起点 p² 的换算:i = (p² - 3) / 2
            // 数值上每次跳 2p(跳过偶数),换算到下标就是每次跳 p
            for (int index = (int)((square - 3) / 2); index < count; index += p)
            {
                composite[index] = true;
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (!composite[i])
            {
                primes.Add(3 + 2 * i);      // 下标还原成数值
            }
        }

        return primes;
    }
}
