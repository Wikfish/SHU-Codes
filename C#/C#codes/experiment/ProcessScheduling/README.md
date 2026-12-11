# ProcessScheduling —— 进程调度模拟

操作系统实验:用 C# 实现「优先数法」和「简单轮转法」两种进程调度算法,
每个时间片打印一帧全部进程的状态与参数。

> 学习过程中整理的知识点笔记见 [NOTES.md](NOTES.md)。

## 规格

| 项 | 值 |
|---|---|
| 进程数 | 固定 **5** |
| 进程状态 | `W` 就绪 / `R` 运行 / `F` 完成 |
| 优先数范围 | 随机 `0 ~ 100` |
| 轮转时间片数范围 | 随机 `2 ~ 4` |
| 所需时间片数范围 | 随机 `2 ~ 10` |
| **ALLTIME** | **剩余**所需时间片数,每片 `-1`,减到 0 即完成 |
| **CPUTIME** | 优先数法恒为 `0`;轮转法每次重新获得 CPU 时**清零**,每片 `+1` |

## 两种算法

### 优先数法(priority)

1. 就绪链按**优先数从高到低**排列
2. 每过一个时间片:运行进程 `ALLTIME −1`、`PRIORITY −3`
3. 先判 `ALLTIME == 0` → 完成;否则判 `现行优先数 >= 链首优先数`
   - 成立 → 继续运行
   - 不成立 → 让出 CPU,按优先数插回链中
4. 没有运行进程时,从链首取一个投入运行(`CPUTIME` 清零)

### 简单轮转法(round robin)

1. 就绪链按**进入次序**排列(本项目按 ID 顺序)
2. 每过一个时间片:运行进程 `ALLTIME −1`、`CPUTIME +1`
3. 先判 `ALLTIME == 0` → 完成;否则判 `CPUTIME == 轮转时间片数`
   - 成立 → 排到链尾
   - 不成立 → 继续运行
4. 没有运行进程时,从链首取一个投入运行(`CPUTIME` 清零)

## 运行

```powershell
cd D:\Codes\C#\C#codes\study\ProcessScheduling
dotnet build

# 交互输入算法名
dotnet run

# 非交互(从文件喂输入)
"priority" | dotnet run
"round robin" | dotnet run

# 指定随机种子,便于复现同一组进程
dotnet run -- 12345
```

> 本项目是**单项目解决方案**,方案级 `dotnet build` 正常工作;也可以指定
> `dotnet build ProcessScheduling.csproj` 或直接用 Visual Studio 打开 `ProcessScheduling.sln`。

算法名**大小写不敏感**,接受 `priority` / `round robin` / `roundrobin` / `rr`。

## 输出格式

```
TYPE THE ALGORITHM:PRIORITY
OUTPUT OF PRIORITY
============================
RUNNING PROC. WAITING QUEUE
3             2 5 4 1
============================
ID          1  2  3  4  5
PRIORITY    2 31 32  6 10
CPUTIME     0  0  0  0  0
ALLTIME     2  6  9  8  6
STATE       W  W  R  W  W
NEXT        0  5  0  1  4
```

- 表格是**转置**的:每行是一个字段,每列是一个进程
- 列**始终按 ID 升序** `1..5`,与链表顺序无关
- `NEXT` 是链指针,`0` 表示链尾
- 每过一个时间片打印一帧;结束时打印 `SYSTEM FINISHED`

## 代码结构

```
ProcessScheduling\
├── ProcessScheduling.sln       解决方案(可用 Visual Studio 直接打开)
├── NuGet.config                包源与包目录配置
├── README.md
├── ProcessScheduling.csproj    项目文件
├── Program.cs                  入口
├── Scheduler.cs                调度核心
├── Pcb.cs                      PCB 定义
├── Printer.cs                  输出格式化
└── 实验要求.txt                 原始实验要求
```

| 文件 | 职责 |
|---|---|
| `Pcb.cs` | `ProcessState` 枚举 + `Pcb` 类(表 1.1 的六个字段) |
| `Scheduler.cs` | 三条链(运行 / 就绪 / 完成)的管理 + 两种算法的时间片推进 |
| `Printer.cs` | 输出格式化(一帧、表头、分隔线) |
| `Program.cs` | 入口:读算法名、随机生成进程、驱动主循环 |

### 数据结构要点

- `Pcb.Next` 存的是**下一个进程的 ID**(`int`),不是对象引用;`0` = 链尾
- 就绪链用 `_headId` / `_tailId` 定位两端 → 挂链尾是 O(1)
- **运行进程不在就绪链里**(见图 1.1),由 `_runId` 单独表示
- 完成链也复用 `Next` 字段,所以已完成进程的 `NEXT` 显示的是完成链的链接

## 两个已知的显示现象(不是 bug)

1. **优先数会变成负数**
   规则是"每过一个时间片优先数 −3",**刻意不设下限**(与教材规则一致),所以一个初始
   优先数为 0 的进程跑几个时间片后会是 `-3`、`-6`…… 比较仍然正确,只是看起来不习惯。

2. **轮转法的 `CPUTIME` 显示的是"本次连续占用",不是累计总量**
   因为每次重新获得 CPU 时清零(否则 `CPUTIME == 轮转片数` 只会在第一轮成立,
   之后永远不换人,退化成先来先服务)。

## 环境提示

- 本机 `nuget.org` 连不上(Schannel TLS 失败),`NuGet.config` 用 VS 离线源。
- 方案级 `dotnet build` 在本机会静默失败,请按项目构建。
