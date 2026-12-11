# PrimeSieve

初等数论练习:多级递归筛 + 奇数表优化。用于学习 C# 语法。

> 学习过程中整理的语法知识点笔记见 [NOTES.md](NOTES.md)。

## 算法思路

普通埃氏筛需要「≤√N 的所有素数」当筛子。这里不硬编码这张表,而是用同一套
筛选逻辑把筛子素数也算出来,一路向上收窄,直到上界小到素数可以直接写出来。

```
N = 1,000,000     用 ≤1000 的 168 个素数作筛子 → 78,498 个素数
  ↓ √
B₁ = 1,000        用 ≤31 的 11 个素数作筛子   → 168 个素数
  ↓ √
B₂ = 31           用 ≤5 的 3 个素数作筛子     → 11 个素数
  ↓ √
B₃ = 5            ≤16,直接取硬编码的 {2,3,5}
```

自底向上算:先由硬编码表得到 ≤5 的素数,再用它们筛出 ≤31 的,依此类推。

实际运行时的分层(自底向上):

| 层 | 上界 | 筛子来源 | 本层素数个数 |
|---|---|---|---|
| 3 | 5 | 硬编码 2,3,5,7,11,13 | 3 |
| 2 | 31 | 3 个素数 | 11 |
| 1 | 1,000 | 11 个素数 | 168 |
| 0 | 1,000,000 | 168 个素数 | 78,498 |

## 项目结构

| 文件 | 职责 |
|---|---|
| `PrimeSieve/Primes.cs` | 算法:`IntegerSqrt` / `BuildBoundLadder` / `SieveLevel` / `Sieve` |
| `PrimeSieve/Program.cs` | 入口:参数解析、计时、输出 |
| `PrimeSieve.Tests/PrimesTests.cs` | MSTest 单元测试 |
| `NuGet.config` | 包源与包目录配置(见下方环境说明) |

## 运行

```powershell
cd D:\Codes\C#\C#codes\study\PrimeSieve
dotnet run --project PrimeSieve              # 默认 N = 1,000,000
dotnet run --project PrimeSieve -- 100       # 指定 N
dotnet run --project PrimeSieve -- -v        # 逐层打印中间结果
```

- 素数走 **stdout**(一行一个),诊断信息走 **stderr**,所以重定向互不干扰
- 参数错误返回码 2,正常返回 0

```powershell
# 重定向时用 cmd,不要用 PowerShell 的 >  —— 后者会把输出耗时从 ~18ms 拖到 4s
cmd /c "dotnet run --project PrimeSieve --no-build -- -v > primes.txt 2> info.txt"
```

## 测试

```powershell
dotnet test PrimeSieve.Tests\PrimeSieve.Tests.csproj
```

### 备用运行器(本机 `dotnet test` 不可用时)

本机 `dotnet test` / Visual Studio 测试资源管理器都会在 testhost 启动阶段崩溃
(`Win32Exception 5: 拒绝访问`,打不开父进程句柄),导致 `TESTRUNABORT`。
此时可以用自带的迷你运行器,它不依赖 TestPlatform:

```powershell
dotnet run --project PrimeSieve.TestRunner
```

它直接反射扫描 `PrimeSieve.Tests.dll`,按 `[DataRow]` 展开调用,输出 31 条结果并汇总。
原理和 MSTest 一样:发现 → 展开 → 逐个执行 → 统计。


## 本机环境注意事项

1. **nuget.org 连不上**:.NET 走 Schannel,握手报
   `SSL connection could not be established`。所以 `NuGet.config` 只启用了
   Visual Studio 自带的离线包源,MSTest 版本因此固定为 3.1.1。
   TLS 修好后把 `nuget.org` 那行注释去掉即可。
2. **包目录固定在 `.nuget-packages`**:由 `NuGet.config` 的 `globalPackagesFolder`
   指定,不需要设 `NUGET_PACKAGES` 环境变量。
3. **方案级 `dotnet build PrimeSieve.sln` 会静默失败**(0 错误但退出码 1)。
   按项目分别构建即可,例如上面测试命令里已经隐含构建了主项目。
4. **`dotnet new` 写模板缓存会被拦**:需要先设 `DOTNET_CLI_HOME` 到可写目录。
5. **`dotnet test` 在 DSH 沙箱里跑不了**:testhost 要打开父进程句柄,被拒绝
   (`Win32Exception 5`)。请在普通终端里运行。

## 已验证结果

π(N) 实测与已知值全部一致:

| N | 10 | 100 | 1,000 | 10,000 | 100,000 | 1,000,000 |
|---|---|---|---|---|---|---|
| π(N) | 4 | 25 | 168 | 1,229 | 9,592 | 78,498 |

10⁶ 规模下:筛选约 15~18 ms,输出约 18 ms;最大素数为 999,983。
