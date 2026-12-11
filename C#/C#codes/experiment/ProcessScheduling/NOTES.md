# ProcessScheduling 学习笔记

操作系统实验:进程调度模拟。实现「优先数法」和「简单轮转法」两种算法,
每过一个时间片打印一帧全部进程的 PCB 状态。

本文件是**学习过程中重点提问的知识点**整理,不是程序完整讲解。

## 项目概览

| 项 | 值 |
|---|---|
| 进程数 | 固定 5 个 |
| 状态 | `W` 就绪 / `R` 运行 / `F` 完成 |
| 优先数范围 | 随机 `0 ~ 100` |
| 轮转时间片数 | 随机 `2 ~ 4` |
| 所需时间片数 | 随机 `2 ~ 10` |
| `ALLTIME` | **剩余**所需时间片数,递减到 0 完成 |
| `CPUTIME` | 优先数法恒为 0;轮转法每次获得 CPU 时清零,每片 +1 |

### 文件分工

| 文件 | 职责 |
|---|---|
| `Pcb.cs` | `ProcessState` 枚举 + `Pcb` 类(表 1.1 六个字段) |
| `Scheduler.cs` | 三条链(运行 / 就绪 / 完成)+ 两种算法的推进 |
| `Printer.cs` | 帧格式输出 |
| `Program.cs` | 入口、随机生成、主循环 |

### 数据结构要点

- `Pcb.Next` 存下一个进程的 **ID**(`int`),不是对象引用;`0` = 链尾
- 就绪链用 `_headId` / `_tailId` → 挂链尾 O(1)
- **运行进程不在就绪链里**,由 `_runId` 单独表示
- 完成链也复用 `Next` 字段

---

# 一、`switch` 表达式

## 本项目的用法

```csharp
public char StateChar => State switch
{
    ProcessState.Ready => 'W',
    ProcessState.Running => 'R',
    _ => 'F',
};
```

## 两层语法叠加

| 层 | 写法 | 含义 |
|---|---|---|
| **表达式体属性** | `public char StateChar => 表达式;` | 等价于 `{ get { return 表达式; } }`,没有 `()` 所以不是方法 |
| **`switch` 表达式** | `State switch { 模式 => 值, ... }` | C# 8 引入的**表达式**(有值),不用 `break` |

## 与 `switch` 语句对比

| | `switch` 语句 | `switch` 表达式 |
|---|---|---|
| 是什么 | 控制流,不产生值 | **表达式,要算出一个值** |
| 分支写法 | `case X: ... break;` | `模式 => 值,` |
| 能放在 `=>` / `=` 右边 | ❌ | ✅ |

**光看标点就能区分:表达式用 `=>` 和逗号,语句用 `case` 和 `break`。**

## `_` 是弃元(兜底)

等价于 `default:`。**枚举漏值又不写 `_` 时(实测):**

```
warning CS8509: switch 表达式不处理其输入类型的所有可能的值(它不是穷举)。
                例如,模式"ProcessState.Finished"未包含在内。
```

运行时(当值恰好是被漏掉的那个):

```
Unhandled exception. SwitchExpressionException
   at ThrowSwitchExpressionException(Object unmatchedValue)
```

**CS8509 是警告不是错误 → 能编译通过 → 运行时炸。**

## 三种写法对比

```csharp
// ① 显式列全(最清楚;将来枚举加值会有编译警告提醒)
ProcessState.Ready    => 'W',
ProcessState.Running  => 'R',
ProcessState.Finished => 'F',

// ② 剩下的用 _(当前写法;短,但将来枚举加值会"悄悄"归到这里)
_  => 'F',
```

---

# 二、迭代器(Iterator)是什么

## 要解决的问题

怎么"逐个访问"一个集合?

| 集合 | 怎么走到下一个 |
|---|---|
| 数组 / `List<T>` | 下标 `i` → `i+1` |
| **链表** | 只能 `node.Next`,**没法下标** |
| 文件 / 数据库 | 读下一行、下一行…… |

每种结构的"往后走"都不一样 → 需要统一抽象。

## 迭代器的本质:一个有状态的「游标」

它只回答两个问题:

| 问题 | 方法 |
|---|---|
| 能往后走一步吗? | `MoveNext()` → `true` / `false` |
| 你现在指着什么? | `Current` |

**"状态"= 我现在指到第几个了。**

## 两个接口(容易混)

| 接口 | 是什么 | 类比 |
|---|---|---|
| `IEnumerable<T>` | **可以被逐个遍历的东西** | **书** |
| `IEnumerator<T>` | **遍历器本身** | **书签** |

```csharp
public interface IEnumerable<out T>
{
    IEnumerator<T> GetEnumerator();      // "给我一个书签"
}

public interface IEnumerator<out T>
{
    T Current { get; }                   // 现在指着哪个
    bool MoveNext();                     // 往后挪一格
    void Reset();                        // 回到开头(基本不用)
    void Dispose();                      // 用完释放
}
```

## `foreach` 的秘密:就三个调用

```csharp
foreach (int n in box) { ... }
```

编译器展开成:

```csharp
IEnumerator<int> cursor = box.GetEnumerator();   // ① 拿游标
while (cursor.MoveNext())                        // ② 能往后走吗
{
    int n = cursor.Current;                      // ③ 现在指着什么
    ...
}
cursor.Dispose();                                // ④ 用完释放
```

**只要实现了这两个接口,`foreach` 就认你** —— 哪怕内部根本不是数组。

## 为什么需要这个抽象

| 好处 | 说明 |
|---|---|
| 统一 | 数组、链表、文件都能 `foreach` |
| 不暴露内部结构 | 调用方不必知道你是数组还是链表 |
| 惰性 | 可以边算边给 |
| 可组合 | **整个 LINQ 都建立在这套协议上** |

## C++ 对照

| | C++ | C# |
|---|---|---|
| 迭代器是什么 | `begin()` / `end()`,`*it` / `++it` | `MoveNext()` / `Current` |
| 实现方式 | 泛型 + 类型协议 | **显式接口** |
| 本质 | 广义指针 | 有状态的游标对象 |

---

# 三、`yield return`

## 本项目的用法

```csharp
public IEnumerable<int> ReadyChain()
{
    int id = _readyHeadId;
    while (id != 0)
    {
        yield return id;               // 交出一个值,然后暂停
        id = Get(id).Next;             // 下次被唤醒才继续
    }
}
```

## 三条路对比

```csharp
// 路 A:先走完,装 List 再返回
public List<int> ReadyChain()
{
    var result = new List<int>();
    for (int id = _readyHeadId; id != 0; id = Get(id).Next) result.Add(id);
    return result;
}

// 路 B:手写游标类(要实现 IEnumerator<int>,20 多行)

// 路 C:yield(本项目)—— 不建容器、不手写游标类
```

## 实测:List 版 vs yield 版

```
=== 写法 A:返回 List ===
  [A] 进入方法,开始走链
  [A]   收集 3 ... 收集 1
  [A] 走完了,把 List 交出去
  调用方拿到 [3, 5, 4, 1]

=== 写法 B:yield return ===
  调用返回了 —— 但上面一条 [B] 都没有!      ← 调用时一行都没执行

  现在开始遍历:
  [B] 进入方法,开始走链
  [B]   交出 3   →  调用方收到 3
  [B]   交出 5   →  调用方收到 5
  ...
```

**调用 `ReadyChain()` 只是拿到一个"待执行的迭代器对象",方法体一行都没跑。**

## 编译器生成的状态机

```csharp
// 你写的(7 行)
public IEnumerable<int> ReadyChain()
{
    int id = _readyHeadId;
    while (id != 0) { yield return id; id = Get(id).Next; }
}

// 编译器生成的(简化示意)
private sealed class ReadyChainIterator : IEnumerable<int>, IEnumerator<int>
{
    private int _state;        // 0=没开始, 1=跑到 while, 2=yield 之后
    private int id;            // ← 局部变量被提升成字段!
    private Scheduler _owner;

    public int Current { get; private set; }

    public bool MoveNext()
    {
        switch (_state)
        {
            case 0: id = _owner._readyHeadId; _state = 1; goto case 1;
            case 1:
                if (id == 0) return false;
                Current = id; _state = 2; return true;    // 停在 yield
            case 2:
                id = _owner.Get(id).Next; _state = 1; goto case 1;
        }
        return false;
    }
}
```

**关键:局部变量 `id` 变成字段 → 暂停期间值不丢,下次能接着走。**

## 配套语法

| 语法 | 作用 |
|---|---|
| `yield return 值;` | 交出值并暂停 |
| `yield break;` | **提前结束迭代** |
| 普通 `return 值;` | ❌ 迭代器方法里不允许 |

## 多个游标:一个"书",多个"书签"

`ReadyChain()` 调用一次 → 一个 `IEnumerable` 对象;
每次 `foreach` → 再取一个**独立的游标**。

实测:

| 实验 | 结果 |
|---|---|
| 同一个 `seq` 连续遍历两次 | 两次都完整输出 `1 2 3` |
| **嵌套遍历同一个 `seq`** | 外层 3 次,内层共 **9 次**(= 3×3)→ 完全独立 |
| `ReferenceEquals(seq.GetEnumerator(), seq.GetEnumerator())` | **False** |

> **因果方向别搞反**:不是因为"同一个迭代器所以 Current 独立",
> 而是因为 **每次 foreach 都拿到不同的游标**,Current 才各自独立。

编译器的小优化:`GetEnumerator()` 在"没人用"时复用对象本身,在"已有人用"时**克隆**一个新实例。

## ⚠️ 坑:`Current` 在 `MoveNext()` 之前是**不确定的**

实测中出现过:还没 `MoveNext()` 就读 `Current`,拿到的是上一次遍历的**残留值**(`3`)。

迭代器契约:**`Current` 只在 `MoveNext()` 返回 `true` 之后才有意义。**

```csharp
var e = seq.GetEnumerator();
Console.WriteLine(e.Current);   // ❌ 未定义行为

while (e.MoveNext())
{
    Console.WriteLine(e.Current);   // ✅
}
```

## 什么时候该用 / 不该用

| ✅ 适合 | ❌ 注意 |
|---|---|
| 只读遍历 | **遍历过程中不要修改被遍历的链** |
| 可能提前结束(只取前几个) | 每次 `foreach` 都**从头重算** |
| 数据量大、不想一次装进内存 | 调试时调用栈会多出 `MoveNext` 帧 |

---

# 四、`string.Join`

## 一句话

**`string.Join(分隔符, 集合)` —— 把集合元素拼成一个字符串,中间用分隔符隔开。**

```csharp
string.Join(" ", new[] { 3, 5, 4, 1 })   // → "3 5 4 1"
```

## 项目里的用法

```csharp
string waiting = string.Join(" ", scheduler.ReadyChain());
//                                ↑ 就绪链 3→5→4→1
//                 → "3 5 4 1"
```

## 实测:换分隔符

| 写法 | 结果 |
|---|---|
| `string.Join(" ", ids)` | `"3 5 4 1"` |
| `string.Join(", ", ids)` | `"3, 5, 4, 1"` |
| `string.Join("-", ids)` | `"3-5-4-1"` |
| `string.Join("", ids)` | `"3541"` |

## 三个细节

| 细节 | 说明 |
|---|---|
| 分隔符只在**元素之间** | `[7,8]` → `"7 8"`(首尾不加);`[7]` → `"7"` |
| **空集合返回空字符串** | `[ ]` → `""` → 就绪队列为空时那一行就是空的 |
| 元素自动 `ToString()` | `object[] { 1, "abc", 2.5, true }` → `"1 \| abc \| 2.5 \| True"` |

## 内部就是一次 `foreach`

所以它能直接吃 `ReadyChain()` 的迭代器 —— 边 `MoveNext` 边拼。

## 等价的手写循环

```csharp
var builder = new StringBuilder();
for (int i = 0; i < ids.Length; i++)
{
    if (i > 0) builder.Append(' ');     // 第一个元素前面不加分隔符
    builder.Append(ids[i]);
}
```

**`Join` 把"第一个元素不加分隔符"这个容易写错的细节封装掉了。**

---

# 五、`StringBuilder`

## 为什么需要:`string` 不可变

```csharp
string s = "abc";
s += "def";        // 不是"改 abc",而是"扔掉 abc,新建 abcdef"
```

每次 `+=` 都新建字符串、复制全部旧内容 → N 次拼接产生 N 个中间串。

`StringBuilder` 内部维护**字符缓冲区**,`Append` 就是往里写。

## 三步模式

```csharp
var sb = new StringBuilder();      // ① 建缓冲区
sb.Append("ID      ");             // ② 反复追加
sb.Append(3);
sb.AppendLine("hello");            //    追加 + 换行
string result = sb.ToString();     // ③ 一次性变成 string
```

## 项目里的用法

```csharp
var builder = new StringBuilder();
builder.AppendLine(Separator);
builder.AppendLine("RUNNING PROC. WAITING QUEUE");
builder.AppendLine(BuildRunningAndQueueLine(scheduler));
AppendRow(builder, "ID", processes, p => p.Id.ToString());
...
Console.Write(builder.ToString());
```

## 为什么把 `builder` 当参数传

因为 **`StringBuilder` 是「引用类型 + 可变」**:

| 类型 | 引用类型? | 可变? | 传进方法能改原对象吗 |
|---|---|---|---|
| `string` | 是 | ❌ 不可变 | **不能** |
| `StringBuilder` | 是 | ✅ 可变 | **能** |

实测:三次 `AppendRow` 调用,内容都写进同一个缓冲区:

```
ID         1   2   3   4   5
STATE      0   1   0   0   0
NEXT       0   5   0   1   4
```

## 实测性能(20000 次拼接)

```
string +=       :    329.9 ms
StringBuilder   :      0.7 ms      ← 快约 470 倍
两者结果相同?   True
```

原因:`+=` 是 O(n²)(每次复制全部已有内容);`StringBuilder` 摊还 O(1)。

## 常用成员

| 成员 | 作用 |
|---|---|
| `new StringBuilder()` | 建空缓冲区 |
| `new StringBuilder(1024)` | **预设容量**,减少扩容 |
| `Append(x)` | 追加,`x` 任意类型(自动 `ToString`) |
| `AppendLine(x)` | 追加 + 换行 |
| `AppendLine()` | 只加换行 |
| `ToString()` | 转成不可变 `string` |
| `Clear()` | 清空,可复用 |
| `Length` | 当前字符数 |

`AppendLine("alpha")` 的结果和 `Append("alpha") + Append(Environment.NewLine)` **完全相同**(实测 `True`)。

## 什么时候不需要它

| 场景 | 该用哪个 |
|---|---|
| 编译期固定拼接 | `+` |
| 循环里拼 2~3 次 | `+` 也行 |
| **循环里拼很多次** | **`StringBuilder`** |

---

# 六、构建产物:`.dll` 和 `.exe` 的关系

## 一句话

> **`.dll` 是程序真身;`.exe` 只是一个"启动器外壳"。**

## 实测(两个方向)

**方向 A:删掉 `.dll`,只留 `.exe`**

```
The application to execute does not exist:
'...\ProcessScheduling.dll'.
退出码: -2147450726
```

**方向 B:删掉 `.exe`,只留 `.dll`**

```
dotnet ProcessScheduling.dll   → 退出码 0,正常跑
```

**结论:exe 可有可无,dll 才是本体。**

## 五个文件的角色

| 文件 | 大小 | 装的是什么 |
|---|---|---|
| `ProcessScheduling.dll` | **14 KB** | **你的代码**(IL 指令 + 类型信息) |
| `ProcessScheduling.exe` | **156 KB** | **启动胶水**:找 .NET、加载 dll、调 `Main` |
| `ProcessScheduling.pdb` | 14 KB | 调试符号(行号、变量名) |
| `ProcessScheduling.runtimeconfig.json` | 268 B | **用哪个 .NET 运行时** |
| `ProcessScheduling.deps.json` | 443 B | **依赖清单** |

## 启动流程

```
① 双击 ProcessScheduling.exe
② apphost 去找 .NET 宿主
③ 读 runtimeconfig.json → 需要 "Microsoft.NETCore.App 9.0.0"
④ 读 deps.json → 要加载哪些 dll
⑤ 加载 ProcessScheduling.dll → 找到 Program.Main → 执行
```

## `runtimeconfig.json` 内容

```json
{
  "runtimeOptions": {
    "tfm": "net9.0",
    "framework": {
      "name": "Microsoft.NETCore.App",
      "version": "9.0.0"
    }
  }
}
```

**这就是"框架依赖发布"的本质**:dll 里**不含运行时**,只写一张"我需要 9.0.0"的便条。

## 历史变化:`.exe` 的地位变了

| 时代 | `.exe` 是什么 | `.dll` 是什么 |
|---|---|---|
| **.NET Framework**(旧) | **真正的程序**(含 IL + `Main`) | 库 |
| **.NET Core / .NET 5+**(现在) | **apphost 启动器**(原生代码) | **程序本体**(含 IL + `Main`) |

> 现在说"编译出一个 exe"其实有点误导:**编译产物永远是 `.dll`**,`.exe` 是顺带生成的启动器。
> 库项目(`OutputType=Library`,如 `PrimeSieve.Tests`)**只有 dll,没有 exe**。

## 三种发布形态

| 形态 | 命令 | 输出 | 目标机要装 .NET? |
|---|---|---|---|
| **框架依赖** | `dotnet publish` | dll + exe + 两个 json | **要** |
| **自包含** | `-r win-x64 --self-contained` | 带整个运行时(60~80 MB) | 不要 |
| **单文件** | `-r win-x64 -p:PublishSingleFile=true` | 真的只有一个 exe | 不要 |

---

# 七、自动生成的代码(`obj` 目录)

## `AssemblyInfo.cs`

```csharp
[assembly: System.Reflection.AssemblyCompanyAttribute("ProcessScheduling")]
[assembly: System.Reflection.AssemblyConfigurationAttribute("Debug")]
[assembly: System.Reflection.AssemblyFileVersionAttribute("1.0.0.0")]
[assembly: System.Reflection.AssemblyVersionAttribute("1.0.0.0")]
```

由 `csproj` 的属性自动生成 —— 和 PrimeSieve 看过的是同一套机制。

## 三个项目的对比

| 项目 | 生成的文件 |
|---|---|
| `PrimeSieve` | AssemblyInfo + AssemblyAttributes(**无 GlobalUsings**) |
| `PrimeSieve.Tests` | AssemblyInfo + AssemblyAttributes + **GlobalUsings.g.cs** |
| `ProcessScheduling` | AssemblyInfo + AssemblyAttributes(**无 GlobalUsings**) |

**为什么没有 `GlobalUsings.g.cs`?** 因为本项目 `<ImplicitUsings>disable</ImplicitUsings>`。

---

# 八、项目配置对比

## `ProcessScheduling.csproj`(8 行)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <RootNamespace>ProcessScheduling</RootNamespace>
    <AssemblyName>ProcessScheduling</AssemblyName>
  </PropertyGroup>
</Project>
```

## 与 `PrimeSieve.csproj` 的差别

| 项 | PrimeSieve | ProcessScheduling |
|---|---|---|
| `<ItemGroup>` | **有**(`InternalsVisibleTo`) | **没有** |

**因为本项目没有测试程序集,不需要那个"给测试开 internal 后门"的配置** ——
这正好说明 `InternalsVisibleTo` 是**测试专用的**,不是必需品。

## `NuGet.config` 的疑问

**一个没有任何包引用的项目,为什么还要它?**

因为 `dotnet restore` 仍会跑,默认会往用户目录的包缓存写 —— 这台机器那个路径不可写。
所以这个文件的作用是**把包目录锁在项目内部**,让还原不越界。

## 最小 csproj 复习

> 最小可用 csproj = `Project Sdk` + `TargetFramework`,**其余全部可选**。
> 不写 `TargetFramework` 会报 `error NETSDK1013`。

---

# 九、思维模型

| 认知 | 内容 |
|---|---|
| **`yield` 不是魔法** | 它就是"手写迭代器类"的语法糖;理解了 `MoveNext` + `Current` 就理解了它 |
| **"书"共享,"书签"独立** | 一个 `IEnumerable` 可以派生出多个互不干扰的游标 |
| **`Current` 有前置条件** | 只在 `MoveNext()` 返回 `true` 之后才有意义 |
| **惰性 = 延迟 + 重算** | 调用时不执行;每次遍历都从头再来 |
| **`string` 不可变,`StringBuilder` 可变** | 这是"能不能传进方法修改"的分水岭,也是性能差距的根源 |
| **`dll` 是程序,`exe` 是外壳** | 删 dll 程序就没了;删 exe 用 `dotnet xxx.dll` 照样跑 |
| **`switch` 表达式要求穷举** | 漏分支只是警告,但运行时会抛 `SwitchExpressionException` |
| **构建产物分三类** | 代码(dll)、启动器(exe)、配置(json) |

---

# 十、可以继续的方向

| 项目 | 说明 |
|---|---|
| **单元测试** | `Scheduler.Tick()` 很适合测:给定初态,断言一个时间片后的字段变化。本项目还没有任何测试 |
| 自包含 / 单文件发布 | 亲手 `dotnet publish` 三种形态,看输出目录大小差异 |
| `Tick()` 逐行讲解 | 本项目最核心的 40 行逻辑还没细讲 |
| 加第三种调度算法 | 比如"最短作业优先",体验扩展点在哪 |
