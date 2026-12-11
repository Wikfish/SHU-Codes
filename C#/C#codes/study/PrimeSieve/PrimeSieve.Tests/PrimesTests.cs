namespace PrimeSieve.Tests;

[TestClass]
public sealed class PrimesTests
{
    // ── IntegerSqrt ───────────────────────────────────────────────────────────

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(1, 1)]
    [DataRow(2, 1)]
    [DataRow(3, 1)]
    [DataRow(4, 2)]
    [DataRow(8, 2)]
    [DataRow(9, 3)]
    [DataRow(15, 3)]
    [DataRow(16, 4)]
    [DataRow(17, 4)]
    [DataRow(1_000_000, 1000)]
    [DataRow(int.MaxValue, 46340)]
    public void IntegerSqrt_向下取整(int input, int expected)
    {
        Assert.AreEqual(expected, Primes.IntegerSqrt(input));
    }

    [TestMethod]
    public void IntegerSqrt_负数应抛异常()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => Primes.IntegerSqrt(-1));
    }

    // ── BuildBoundLadder ──────────────────────────────────────────────────────

    [TestMethod]
    public void BuildBoundLadder_一百万应得四层()
    {
        int[] bounds = Primes.BuildBoundLadder(1_000_000, Primes.BaseLimit);

        CollectionAssert.AreEqual(new[] { 1_000_000, 1000, 31, 5 }, bounds);
    }

    [TestMethod]
    [DataRow(5)]
    [DataRow(11)]
    [DataRow(16)]
    public void BuildBoundLadder_不超过基限时应立即停止(int n)
    {
        int[] bounds = Primes.BuildBoundLadder(n, Primes.BaseLimit);

        CollectionAssert.AreEqual(new[] { n }, bounds);
    }

    [TestMethod]
    public void BuildBoundLadder_每一层都是上一层的整数平方根()
    {
        int[] bounds = Primes.BuildBoundLadder(10_000_000, Primes.BaseLimit);

        for (int i = 1; i < bounds.Length; i++)
        {
            Assert.AreEqual(Primes.IntegerSqrt(bounds[i - 1]), bounds[i]);
        }

        Assert.IsTrue(bounds[^1] <= Primes.BaseLimit);
    }

    // ── Sieve:结果个数 ────────────────────────────────────────────────────────

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(1, 0)]
    [DataRow(2, 1)]
    [DataRow(3, 2)]
    [DataRow(10, 4)]
    [DataRow(100, 25)]
    [DataRow(1000, 168)]
    [DataRow(10_000, 1229)]
    [DataRow(100_000, 9592)]
    [DataRow(1_000_000, 78498)]
    public void Sieve_素数个数符合已知pi值(int n, int expectedCount)
    {
        List<int> primes = Primes.Sieve(n);

        Assert.AreEqual(expectedCount, primes.Count);
    }

    // ── Sieve:结果正确性 ─────────────────────────────────────────────────────

    [TestMethod]
    public void Sieve_区间内所有素数都被找到()
    {
        // 暴力枚举做对照:小于一万的素数逐个试除
        List<int> actual = Primes.Sieve(10_000);
        List<int> expected = new();

        for (int value = 2; value <= 10_000; value++)
        {
            if (IsPrime(value))
            {
                expected.Add(value);
            }
        }

        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Sieve_结果必须严格递增且都是素数()
    {
        List<int> primes = Primes.Sieve(100_000);

        for (int i = 0; i < primes.Count; i++)
        {
            Assert.IsTrue(IsPrime(primes[i]), $"{primes[i]} 不是素数");

            if (i > 0)
            {
                Assert.IsTrue(primes[i] > primes[i - 1], "结果没有严格递增");
            }
        }
    }

    // ── Sieve:分层回溯 ────────────────────────────────────────────────────────

    [TestMethod]
    public void Sieve_详细模式应报告四层且数字对得上()
    {
        var trace = new List<LevelInfo>();

        Primes.Sieve(1_000_000, trace.Add);

        Assert.AreEqual(4, trace.Count);

        // 自底向上:5 → 31 → 1000 → 1000000
        CollectionAssert.AreEqual(
            new[] { 5, 31, 1000, 1_000_000 },
            trace.Select(level => level.Bound).ToArray());

        CollectionAssert.AreEqual(
            new[] { 3, 11, 168, 78498 },
            trace.Select(level => level.PrimeCount).ToArray());

        // 最内层来自硬编码表,其余三层的筛子个数依次是 3、11、168
        Assert.IsTrue(trace[0].FromBase);
        CollectionAssert.AreEqual(
            new[] { 3, 11, 168 },
            trace.Skip(1).Select(level => level.SievePrimeCount).ToArray());
    }

    // ── 辅助 ─────────────────────────────────────────────────────────────────

    private static bool IsPrime(int value)
    {
        if (value < 2)
        {
            return false;
        }

        if (value % 2 == 0)
        {
            return value == 2;
        }

        for (int divisor = 3; (long)divisor * divisor <= value; divisor += 2)
        {
            if (value % divisor == 0)
            {
                return false;
            }
        }

        return true;
    }
}
