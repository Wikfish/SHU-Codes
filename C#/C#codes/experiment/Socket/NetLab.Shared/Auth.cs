namespace NetLab.Shared;

/// <summary>
/// 用户身份校验，模拟一张账号表。
///
/// 真实系统账号存在数据库里、口令存哈希值，这里为了简单直接写死三组账号且口令明文，
/// 报告里已注明这是简化处理。
/// </summary>
public static class Auth
{
    private static readonly Dictionary<string, string> Users = new(StringComparer.Ordinal)
    {
        ["alice"] = "123456",
        ["bob"] = "abc123",
        ["carol"] = "pw2024",
    };

    /// <summary>校验用户名和口令。</summary>
    public static bool TryLogin(string user, string password)
        => Users.TryGetValue(user, out string? stored) && stored == password;

    /// <summary>只读的账号表，启动时打印出来方便演示。</summary>
    public static IReadOnlyDictionary<string, string> Accounts => Users;
}
