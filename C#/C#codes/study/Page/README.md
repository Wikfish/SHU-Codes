# 请求页式存储管理

操作系统实验三。模拟四种页面置换算法(FIFO、LRU、Clock、OPT),统计缺页次数与缺页率,并输出对比表。

## 运行

需要 .NET 9 SDK。

```powershell
dotnet run -- <输入文件> [输出文件]
```

例:

```powershell
dotnet run -- samples/sample3.txt
dotnet run -- samples/sample3.txt result.txt
```

第二个参数不写时只输出到屏幕。

退出码:`0` 表示正常跑完,`2` 表示输入文件有问题(文件不存在、缺少 PAGES/FRAMES 行、序列里有非整数、页框数小于 1)。

## 输入格式

```
PAGES: 7 0 1 2 0 3 0 4 2 3 0 3 2 1 2 0 1 7 0 1
FRAMES: 3
```

- `PAGES` 是页面访问序列,空格、制表符、逗号都当分隔符
- `FRAMES` 是物理页框数,必须大于 0
- 关键字大小写不敏感
- **`PAGES:` 后面可以什么都不写**,表示空序列(序列长度为 0),这是合法的边界输入

## 样例文件

| 文件 | 内容 | 用途 |
|---|---|---|
| `samples/sample3.txt` | 20 次访问,3 个页框 | 指导书示例,主验收用例 |
| `samples/belady3.txt` | 12 次访问,3 个页框 | Belady 异常对照(3 帧) |
| `samples/belady4.txt` | 同序列,4 个页框 | Belady 异常对照(4 帧) |
| `samples/single-frame.txt` | 20 次访问,1 个页框 | 边界:页框数最小 |
| `samples/same-page.txt` | 全是同一个页,3 个页框 | 边界:命中率极高 |
| `samples/empty.txt` | 空序列 | 边界:序列长度为 0 |

## 输出格式

```
INPUT:
PAGE SEQUENCE: 7 0 1 2 0 3 0 4 2 3 0 3 2 1 2 0 1 7 0 1
FRAME COUNT: 3

===== FIFO Page Replacement Algorithm =====
Access page 7: Memory[7], Page fault
Access page 0: Memory[7,0], Page fault
Access page 1: Memory[7,0,1], Page fault
Access page 2: Memory[2,0,1], Page fault
Access page 0: Memory[2,0,1], No page fault
...
FIFO Algorithm Statistics: Total accesses=20, Page faults=15, Fault rate=75.00%

===== LRU Page Replacement Algorithm =====
...
LRU Algorithm Statistics: Total accesses=20, Page faults=12, Fault rate=60.00%

===== Clock Page Replacement Algorithm =====
Access page 7: Memory[7(1)], Page fault
...
Clock Algorithm Statistics: Total accesses=20, Page faults=14, Fault rate=70.00%

===== OPT Page Replacement Algorithm =====
...
OPT Algorithm Statistics: Total accesses=20, Page faults=9, Fault rate=45.00%

===== PERFORMANCE COMPARISON =====
ALGORITHM    FRAMES  TOTAL  FAULTS  FAULT RATE
FIFO              3     20      15      75.00%
LRU               3     20      12      60.00%
Clock             3     20      14      70.00%
OPT               3     20       9      45.00%
```

Clock 的内存状态带访问位,写成 `页号(访问位)`。

## 四种算法

| 算法 | 淘汰谁 | 数据结构 |
|---|---|---|
| FIFO | 最早进入内存的 | 环形下标,原地覆盖 |
| LRU | 最近最久没被访问的 | 列表,尾部是最新访问的 |
| Clock | 环形扫描访问位,遇 0 淘汰 | 页框 + 访问位 + 指针 |
| OPT | 未来最久不会被访问的 | 向后扫描整个序列 |

## 自检数字

同一份输入跑出来的缺页次数:

| 样例 | 页框 | 访问数 | FIFO | LRU | Clock | OPT |
|---|---|---|---|---|---|---|
| `sample3` | 3 | 20 | 15 | 12 | 14 | 9 |
| `belady3` | 3 | 12 | 9 | 10 | 9 | 7 |
| `belady4` | 4 | 12 | 10 | 8 | 10 | 6 |
| `single-frame` | 1 | 20 | 20 | 20 | 20 | 20 |
| `same-page` | 3 | 10 | 1 | 1 | 1 | 1 |
| `empty` | 3 | 0 | 0 | 0 | 0 | 0 |

在 `belady3` 和 `belady4` 之间可以看到 FIFO 的反常现象:页框从 3 增加到 4,缺页次数反而从 9 升到 10,这就是 Belady 异常。同一组数据里 LRU 和 OPT 都是增加的页框数带来更少的缺页。

## 关于指导书里的示例数字

指导书 3.5.2 的示例表格写的是 FIFO 12、LRU 10、Clock 11、OPT 7,但指导书 3.9 附带的 C++ 参考代码跑同一组输入得到的是 15、12、14、9。

把参考代码逐行移植后验证过,得到的就是 15/12/14/9;手工推演 FIFO 也是 15。这组序列是《操作系统概念》里讲页面置换的经典例子,教材给的答案是 FIFO 15、LRU 12、OPT 9。

**本项目以参考代码的结果为准**,即 15/12/14/9。指导书 3.5.2 表格里的那四个数应该是套用了别的输入。

另外 3.5.2.1 的 FIFO 过程描述里写"淘汰 7,内存[0,1,2]",而参考代码是原地替换,实际显示为 `[2,0,1]`。两者页集合相同,只是显示顺序不同。本项目跟参考代码一致。

## 文件结构

| 文件 | 内容 |
|---|---|
| `Program.cs` | 入口:读文件、跑四种算法、输出对比表 |
| `IPageAlgorithm.cs` | 四种算法共用的接口 |
| `Simulator.cs` | 通用模拟循环:逐次访问、打印过程、统计 |
| `InputParser.cs` | 解析输入文件 |
| `OutputSink.cs` | 屏幕与文件同时输出 |
| `FifoAlgorithm.cs` | FIFO |
| `LruAlgorithm.cs` | LRU |
| `ClockAlgorithm.cs` | Clock |
| `OptAlgorithm.cs` | OPT |

四个算法类只实现 `Access()` 和 `MemoryText()`,遍历序列、打印、计数都在 `Simulator` 里,所以四种算法的过程输出格式天然一致。

## 本机环境提示

`nuget.org` 在本机连不上,但本项目没有任何 NuGet 包依赖,`dotnet build` / `dotnet run` 可以直接用。
