# 死锁观察与避免 学习笔记

操作系统实验二。两道题:银行家算法(可选是否预防)和有序资源使用法。

本文件记录**这个项目里新学到的语法/特性**,以及**算法设计上值得记的点**。

## 项目概览

| 项 | 值 |
|---|---|
| 进程数 | 固定 3 |
| 资源数 | 题一 10 个单一资源;题二 3 类(R1=2, R2=3, R3=4) |
| 输入 | 从文本文件读,格式照指导书示例 |
| 输出 | 屏幕 + 文件(第二个命令行参数) |

### 文件分工

| 文件 | 内容 |
|---|---|
| `Program.cs` | 入口,读输入、判断题型、分派 |
| `BankerSimulator.cs` | 题一:银行家算法(对应图 2.1/2.2/2.3) |
| `OrderedResourceSimulator.cs` | 题二:有序资源使用法 |
| `OutputSink.cs` | 屏幕加文件的输出通道、输入行解析 |

### 样例

| 文件 | 预期 |
|---|---|
| `banker-prevent.txt` | OPTION=0,21 步全部完成 |
| `banker-deadlock.txt` | OPTION=1,同样序列在第 6 步死锁 |
| `ordered.txt` | 按序申请,全部完成 |
| `ordered-violation.txt` | 进程 1 先要 R2 再要 R1,被拒绝 |

---

# 一、元组(Tuple)

## 概念

把几个值临时打包,不用先定义类型。

```csharp
var pair = (1, 2);                          // 无名
var named = (ResourceClass: 1, Amount: 2);  // 命名
```

| 写法 | 访问 |
|---|---|
| 无名 | `pair.Item1`、`pair.Item2` |
| 命名 | `named.ResourceClass` |

**命名之后 `Item1` 照样能用** —— 名字只是别名。

## 底层是 `ValueTuple`

```
var t = (1, 2) 的类型:ValueTuple`2
是值类型吗:True
```

| 元组 | 底层类型 |
|---|---|
| `(int, int)` | `ValueTuple<int, int>` |
| `(int, string, bool)` | `ValueTuple<int, string, bool>` |

> 区分:`System.Tuple`(老,引用类型)vs `System.ValueTuple`(新,C# 7 起)。`( )` 语法对应后者。

## 解构

三种合法写法:

```csharp
var (v1, v2) = info;          // 前置 var,每个元素各自推断
(int v3, int v4) = info;      // 显式写类型
(var v5, var v6) = info;      // 每个元素单独 var
```

**非法混写(实测)**:

```csharp
var (v5, var v6) = info;      // ❌ error CS1003: 语法错误,应输入","
```

**规则:`var` 要么写在括号外管全部,要么写在括号里管每个,不能混。**

不声明、只赋值时:

```csharp
(p, q) = info;                // 左边是已有变量,没有 var 也没有类型
```

## 等价的展开

```csharp
var (level, bound) = info;
// 等价于
int lv;
int bd;
info.Deconstruct(out lv, out bd);
```

**解构 = 调一次 `Deconstruct`,把 `out` 参数接出来。**

## 名字只在编译期

| 场景 | 名字还在吗 |
|---|---|
| 直接用 | ✅ |
| 赋给另一个元组变量,写别的名字 | ✅ 用新名字 |
| 转成 `object` | ❌ 只剩 `(1, 2)` |
| 序列化 | ❌ 变成 `Item1`/`Item2` |

## 元组是**可变**的(和 record 不同)

```csharp
var t = (ResourceClass: 1, Amount: 2);
t.Item1 = 99;                 // ✅ 可以
t.ResourceClass = 7;          // ✅ 命名只是别名,改的是同一个字段
```

**`ValueTuple` 的元素是 `public` 字段,不是属性。**

对比:

| | 元组 | `readonly record struct` |
|---|---|---|
| 能不能改 | **能** | 不能 |
| 元素是什么 | public **字段** | 属性(`init`) |

## 其他实用点

```csharp
var (a, b) = (b, a);                         // 交换变量
default((int, string))                       // (0, null)
var grid = new Dictionary<(int,int), string>();   // 可以当字典 key(值相等 + GetHashCode)
foreach (var (key, value) in dictionary)     // foreach 里直接解构
```

## 元素顺序必须匹配

```csharp
(int, string) first  = (1, "x");
(string, int) second = ("x", 1);             // 不能互相赋值
```

**但 `GetType().Name` 都显示 `ValueTuple`2`(泛型参数被省略),调试时别看 `Name` 判断类型。**

## `record` 也能解构

```csharp
internal readonly record struct LevelInfo(int Level, int Bound);
var (level, bound) = new LevelInfo(2, 1000);   // ✅ record 自动生成 Deconstruct
```

**凡是带 `Deconstruct` 方法的类型都能解构**,元组只是"自带"的一种。

## 元组 vs record 取舍

| | 元组 | `record struct` |
|---|---|---|
| 定义成本 | 0 行 | 1 行 |
| 可变性 | 可变 | 可加 `readonly` |
| 能加方法 | ❌ | ✅ |
| 序列化 | `Item1`/`Item2` | 属性名 |
| 适合 | 方法内部临时用 | 跨模块传、长期维护 |

**判断标准:这个名字会不会传出去?**

## 项目里的用法

```csharp
// OrderedResourceSimulator.cs:17
private readonly List<(int ResourceClass, int Amount)>[] _claims;

// :99
(int resourceClass, int amount) = _claims[process][_count[process]];
```

---

# 二、`using var` 和 `IDisposable`

## 为什么需要

GC 管内存,但**不管文件句柄、数据库连接、锁**。这些必须手动还。

```csharp
public interface IDisposable
{
    void Dispose();      // "还东西"的地方
}
```

## 两种写法

```csharp
// 老:using 语句块,出块就释放
using (var t = new Tracker("老"))
{
    t.Work();
}

// 新(C# 8):using 声明,作用域结束才释放
using var t = new Tracker("新");
t.Work();
```

## 释放时机是「作用域」,不是「下一行」

| 写在哪 | 什么时候释放 |
|---|---|
| 方法体内 | **方法返回时** |
| `if` / `for` 块内 | **块结束时** |

实测:

```
[新写法] 创建
[新写法] 干活
方法体最后一行 —— 这里还没释放
[新写法] Dispose          ← 方法结束才释放
```

## 多个资源:逆序释放

```
[第一个] 创建
[第二个] 创建
[第二个] Dispose          ← 后创建的先释放
[第一个] Dispose
```

**因为后创建的通常依赖先创建的**(`StreamWriter` 依赖 `FileStream`)。

## `Dispose()` 必须实现(CS0535)

```csharp
internal class Bad : IDisposable { }      // ❌
```

```
error CS0535: "Bad"不实现接口成员"IDisposable.Dispose()"
```

**四种不需要自己写的情况:**

| 情况 | 说明 |
|---|---|
| 基类已实现 | 派生类继承,不用重写 |
| 抽象类 | 可以 `public abstract void Dispose();` 推给子类 |
| 显式接口实现 | `void IDisposable.Dispose()` —— 只能通过接口调用 |
| 结构体 | 规则相同,可 `: IDisposable` |

## 三条实践

**① 幂等(可以调多次)**

```csharp
public void Dispose()
{
    if (_disposed) return;
    _disposed = true;
    ...
}
```

**② 释放后再用,抛 `ObjectDisposedException`**

**③ `Dispose()` 不一定是"释放"** —— 可以是刷新缓冲、归还连接、释放锁。

## 限制:`using var` 不能用于字段

字段生命周期不由方法作用域决定 → 类自己实现 `IDisposable`,由**使用它的人** `using`。

## ⚠️ `using` 有两个意思

```csharp
using System.IO;                   // ① using 指令:引入命名空间
using var file = File.Open(...);   // ② using 声明:自动释放
```

## 项目里的用法

```csharp
// Program.cs:33
using var sink = new OutputSink(outputPath);
```

对应流程图 2.1 最后那步「关闭输出文件」。

```csharp
// OutputSink.cs
public void Dispose() => _file?.Dispose();     // ?. 因为只输出屏幕时是 null
```

---

# 三、范围运算符 `..`

## 左闭右开

```csharp
string text = "abcdefgh";
//             01234567

text[1..4]      // "bcd"      取 1、2、3,不含 4
```

## 四种省略

| 写法 | 含义 | 结果 |
|---|---|---|
| `text[1..4]` | 1 到 3 | `"bcd"` |
| `text[5..]` | 5 到末尾 | `"fgh"` |
| `text[..3]` | 开头到 2 | `"abc"` |
| `text[..]` | 全部 | `"abcdefgh"` |

## 配合 `^`

```csharp
text[^3..]      // "fgh"      最后 3 个
text[..^1]      // "abcdefg"  去掉最后一个
text[1..^1]     // "bcdefg"   去掉首尾
```

## 底层

```
var range = 2..5 的类型:Range
Start = 2(从末尾算? False)
End   = 5(从末尾算? False)
```

| 类型 | 表示 |
|---|---|
| `System.Index` | 一个位置(`5` 或 `^2`) |
| `System.Range` | 一对 `Index`(`Start` / `End`) |

```csharp
Range r = 1..3;
text[r];        // 可以先存起来再用
```

## 哪些类型支持

| 类型 | `[1..3]` 得到 | 机制 |
|---|---|---|
| 数组 | 新数组(复制) | 编译器内建 |
| `string` | 新字符串 | 编译器内建 |
| `Span<T>` | 视图(不复制) | `Slice` 方法 |
| `List<T>` | 新 `List<T>` | **`Slice(int,int)` 方法**(.NET 9) |

实测 `List<T>` 内部:

```
方法:Slice(Int32 start, Int32 length)  → 返回 List`1
```

**C# 的范围索引是"基于模式"的:有 `Slice(int,int)` 就能用 `[a..b]`。**

> 旧版 .NET 上 `List<T>` 没有这个 `Slice`,想跨版本稳妥用 `list.GetRange(1, 2)`。

## 数组切片是**复制**

```
numbers[1..4] = [20, 30, 40]
原数组没变     = [10, 20, 30, 40, 50]
是同一个数组吗 = False
```

| 想要 | 用什么 |
|---|---|
| 独立副本 | `arr[1..4]` |
| 不复制 | `arr.AsSpan()[1..4]` |

## 三个坑

1. **右端不包括**
2. **越界抛 `ArgumentOutOfRangeException`**,不自动截断
3. **空范围合法**:`text[3..3]` 长度 0

## 项目里的用法

```csharp
// OutputSink.cs:44
return cut < 0 ? line : line[(cut + 1)..];      // 跳过分隔符,取后面整段

// OutputSink.cs:85
return end > begin ? int.Parse(line[begin..end]) : 0;
```

等价的老写法:

```csharp
line.Substring(cut + 1)              ≡ line[(cut + 1)..]
line.Substring(begin, end - begin)   ≡ line[begin..end]
```

---

# 四、其他新用到的 API

| API | 位置 | 要点 |
|---|---|---|
| `Clone()` + 强转 | `BankerSimulator.cs:204` | 返回 `object`(`ICloneable` 时代的签名),必须 `(int[])` 转回;浅拷贝 |
| `StringComparison` | `Program.cs:54` 等 | 解析关键字用 `Ordinal`,不要用语言相关的比较 |
| `ToUpperInvariant` | `Program.cs:72` | 与 `ToUpper()` 有区域差异(见下) |
| `Split` + 选项 | `OutputSink.cs:50` | 解析文本基本都要 `RemoveEmptyEntries` |
| `Array.Empty<T>()` | `Program.cs:113` | 空数组单例,零分配 |
| 内插对齐 | `OrderedResourceSimulator.cs:170` | `{值,5}` 右 / `{值,-5}` 左 |
| `new string(char, n)` | `BankerSimulator.cs:84` | 生成 n 个重复字符 |
| `char.IsDigit` | `OutputSink.cs:74` | ⚠️ 不只认 ASCII 0-9 |

## `ToUpper` vs `ToUpperInvariant`

实测(把 `CurrentCulture` 切到 `tr-TR`):

```
"file".ToUpper()          = FİLE        ← 带点的 İ
"file".ToUpperInvariant() = FILE
```

**土耳其语里 `i` 的大写是 `İ`。所以处理关键字一律用 `Invariant`。**

## `Split` 的「空段」

分隔符连续出现、或在两端时,切出**长度为 0 的字符串**:

| 输入 | `.Split(',')` |
|---|---|
| `a,b` | `["a", "b"]` |
| `a,,b` | `["a", "", "b"]` |
| `,a` | `["", "a"]` |
| `a,` | `["a", ""]` |
| `""` | `[""]` ← **长度 1,不是 0** |

### 三个翻车现场

**① 多余空格让 `int.Parse` 崩**

```
"1  2   3".Split(' ') → 6 段:["1", "", "2", "", "", "3"]
int.Parse("") → FormatException
```

**② 末尾逗号多出一列**

```
"张三,20,".Split(',') → 3 列:["张三", "20", ""]
```

**③ 空字符串切出 1 段**

```
"".Split(',') 长度 = 1
加 RemoveEmptyEntries 之后 = 0
```

### 空段 ≠ 空格段(关键)

```csharp
"a, ,b".Split(',')  →  ["a", " ", "b"]
```

| 内容 | 长度 | `RemoveEmptyEntries` 删吗 |
|---|---|---|
| `""` | 0 | ✅ 删 |
| `" "` | 1 | ❌ **不删** |

**空格段要另外用 `TrimEntries`:**

```csharp
message.Split(new[] { ',' },
    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
```

## `Array.Empty<T>()` 解决的需求

**"方法要求返回数组,但这次没有结果,又必须返回点什么 → 返回空数组。"**

| 返回 | 语义 |
|---|---|
| `null` | 失败了 / 无从谈起 |
| `Array.Empty<T>()` | **查了,但零个** |

好处:调用方不用判空。

```csharp
foreach (int x in FindBigger(...)) { }     // 零个时循环体不执行,完全正常
```

实测:

```
Array.Empty 两次是同一个对象:True       ← 单例,零分配
和 new int[0] 是同一个吗    :False
```

**需要多个零长度数组时不用自己声明** —— 每次调用拿到的都是同一个实例。

**反例**:要往里加元素时不能用(长度固定 0)。

## `char.IsDigit` 不只认 ASCII

```
char.IsDigit('7')  : True
char.IsDigit('２') : True      ← 全角数字也算
char.IsDigit('a')  : False
```

**它判断的是 Unicode 的"十进制数字"(Nd 类)**,包括全角、阿拉伯-印度数字等。

| 方法 | 范围 |
|---|---|
| `char.IsDigit` | 十进制数字(Nd) |
| `char.IsNumber` | 更大,含罗马数字 `Ⅷ`、带圈数字 `①` |

要严格限 ASCII:`c >= '0' && c <= '9'`。

## `string` 的构造

```csharp
new string()                     // ❌ CS1729:没有无参构造
new string('*', 5)               // "*****"
new string('x', 0)               // ""(长度 0)
new string(char[])               // "hello"
new string(char[], start, len)   // "ell"
```

**`string` 的构造函数都是"从别的表示形式造字符串",没有"拷贝另一个字符串"的版本** —— 因为不可变,直接赋值共享同一对象即可。

对比普通类:

| | 普通类 | `string` |
|---|---|---|
| 构造后能改吗 | 通常能 | **不能** |
| 常用创建方式 | `new Foo()` 再设属性 | **字面量** |
| 构造函数用途 | 初始化状态 | **转换表示形式** |

---

# 五、一个语法区分:`new List<T>(3)` vs `new List<T>[3]`

**这是最容易看错的写法。** 方括号还是圆括号,决定是数组还是 List:

| 写法 | 是什么 | 关键数据 |
|---|---|---|
| `new List<int>**(3)**` | **一个** List | `Count=0`, `Capacity=3` |
| `new List<int>**[3]**` | **数组**,3 个格子 | `Length=3`,**元素全是 null** |

```
=== 方括号 ===
  类型      : List`1[]      ← 数组
  Length    : 3
  [0] 是 null 吗 : True
```

## 所以必须补填充循环

```csharp
var claims = new List<(int,int)>[ProcessCount];     // 3 个空槽位

for (int i = 0; i < ProcessCount; i++)
{
    claims[i] = new List<(int,int)>();              // 每个槽位建一个
}
```

## 类型命名的陷阱

`new List<(int,int)>[3]` 里的 `List<(int,int)>` 是**元素类型**,不是"要创建 List"。

**规则:**

> **`new X[...]` 永远创建数组,`X` 是元素类型。**
> **`new X(...)`(圆括号)才创建 `X` 本身。**

对照:

```csharp
new int[3]              // 3 个格子,每格一个 int
new Pcb[3]              // 3 个格子,每格一个 Pcb
new List<int>[3]        // 3 个格子,每格一个 List<int>
```

**`var` 把 `[]` 藏起来了,所以容易误读。写全类型就清楚:**

```csharp
List<(int,int)>[] claims = new List<(int,int)>[3];
//      ↑↑ 类型就是"List 的数组"
```

## 交错数组 `int[][]`

```csharp
_held = new int[_processCount][];
//                  ↑      ↑↑
//               长度 3   每个元素还是 int[]
```

`new int[3][]` = 3 个格子,每格放一个 `int[]`。**外层先建,内层再逐个 new。**

## 值的默认值

| 数组元素类型 | 初始值 |
|---|---|
| `int`、`bool`、`struct` | 默认值(0、false) |
| `class`、`List<T>`、`string` | **null** |

**C# 的可空检查不追踪数组元素** —— 读 `claims[0]` 不会警告"可能为 null",这个坑要自己记。

---

# 六、算法的巧妙设计

## ① 一个开关只控制「要不要回滚」

```csharp
if (IsSafe())                     → 分配(信息6)
else if (用预防算法)               → 撤回(信息4)
else                              → 不撤回,照分(信息5)
```

**两种模式流程完全一样,只差"不安全时回不回滚"。**

| 模式 | 第 2 步 | 结果 |
|---|---|---|
| 预防 | `IF ALLOCATED,DEADLOCK MAY OCCUR` | 21 步跑完 |
| 不预防 | `...RESOURCE IS ALLOCATED ANYWAY` | 第 6 步死锁 |

## ② 假定分配 → 试算 → 撤销

`IsSafe()` **无参**,只看当前状态:

```csharp
_allocation[process] += amount;      // ① 假定分配
_remainder -= amount;

if (IsSafe()) { ... }                // ② 用真实状态问一次

_allocation[process] -= amount;      // ③ 不安全,原路撤回
_remainder += amount;
```

**好处:判定逻辑完全不用知道有"假设"这回事**,签名保持干净。

反例:如果让 `IsSafe(int assumedProcess, int assumedAmount)`,所有判断都要区分"假设的"和"真实的"。

## ③ 安全性检查:只找一条能跑完的路

```csharp
if (held[i] + available >= _maxClaim[i])
{
    available += held[i];       // 虚拟归还
    held[i] = 0;
    pending[i] = false;
    progress = true;
    break;                      // ← 有进展就重新从头扫
}
```

**三个设计点:**

1. 判断依据是"**最终需求**"(`已占 + 剩余 ≥ 最大需求`),不管中间申请几次
2. 模拟"进程跑完后归还资源",让 `available` 越算越多
3. **一旦有进展就 `break` 重扫** —— 因为 `available` 变大了,之前不满足的可能现在满足

**最容易漏的是第 3 点。** 如果继续往下扫不回头,前面扫过的进程会被错过。

复杂度最坏 O(n²),n=3 无所谓。

## ④ 死锁判据:不检测环,只检测"没有进展"

```csharp
if (!progressed)
{
    _out.Line("DEADLOCK OCCURRED, ...");
}
```

| 做法 | 需要什么 |
|---|---|
| 找环(教科书) | 资源分配图 + 环检测 |
| **找"没有进展"** | **一个 bool** |

**死锁 = 所有进程都在等一个永远满足不了的资源。所以"没有任何进程能推进"就是死锁。**

在"单类资源 + 请求序列"这个模型里两者等价,但后者简单一个数量级。

## ⑤ 被拒绝的申请必须留在原地(踩过的坑)

第一版无条件前进游标:

```csharp
_count[process]++;      // ❌ 无条件
```

结果 P2 要 5 个被拒,**直接跳过去执行下一条"要 1 个"**:

```
(5)2 1 1 3        ← P2 只要到 1 个,永远没拿到那 5 个
```

正确做法:

| 情况 | 游标前进? |
|---|---|
| 申请成功 / 释放成功 / 终止 | ✅ |
| **被拒(资源不够或不安全)** | ❌ **留着,下一轮重试** |
| 输入错误(超最大需求) | ✅(这条作废) |

**改完后轨迹和手算的 21 步完全一致。**

> **这个细节是"模拟"和"演戏"的分界线** —— 有没有它都能跑,但只有前者可信。

## ⑥ 题二:一个整数破坏循环等待

```csharp
private readonly int[] _lastClass;      // 每个进程上次申请到第几类

if (resourceClass < _lastClass[process])     // 核心判定,两行
{
    ... ORDER VIOLATED
}
```

**为什么能防死锁:** 死锁的必要条件之一是「循环等待」。制造环需要"P1 等 P2、P2 等 P1"。**强制所有进程按 R1→R2→R3 单一方向申请,等待关系必然是单向的,环无处生成。**

**代价对比:**

| | 银行家 | 有序资源 |
|---|---|---|
| 每次分配开销 | O(n²) 安全性检查 | **O(1)** |
| 对进程的约束 | 无 | **必须按序申请** |

**用运行时的自由,换检查的开销。**

## ⑦ 两个模拟器骨架完全相同

```csharp
while (true)
{
    bool progressed = false;
    for (每个未完成进程)
    {
        if (TryOneClaim(i)) progressed = true;
        if (全部完成) return true;
    }
    if (!progressed) return false;      // 死锁
}
```

**"多轮扫描 + 无进展即停"是调度模拟的通用骨架,算法差异只是 `TryOneClaim` 这一小块。**

## ⑧ 解析上的两个陷阱

### `MAXCLAIM` 必须先判,因为它含 `CLAIM`

```csharp
"MAXCLAIM OF PROCESS 1 IS: 6"
```

这行**同时包含** `MAXCLAIM` 和 `CLAIM OF PROCESS` 两个关键字。

先判 `CLAIM OF PROCESS` 的话,最大需求量会被当成请求序列解析。**长的关键字先判。**

### 取分隔符右边:一行吃掉两种格式

```csharp
int cut = Math.Max(line.LastIndexOf(':'), line.LastIndexOf('='));
return cut < 0 ? line : line[(cut + 1)..];
```

同时处理 `OPTION =0` 和 `CLAIM OF PROCESS 1 IS: 1 2 3`。

**但题二的 `1:1 2:2 3:1 0` 里还有冒号**,`LastIndexOf` 会切错,所以题二单独用 `IndexOf(':')`(第一个冒号)。

**同一个需求两种切法,因为数据格式不同。**

---

# 七、思维模型

| 认知 | 内容 |
|---|---|
| **元组是"可变的小包裹"** | 元素是 public 字段,能改;要不可变用 `readonly record struct` |
| **名字只在编译期** | 元组的元素名 / 泛型参数在运行时都看不见 |
| **`using var` 跟着作用域** | 不是"下一行",是"这个 `{ }` 结束" |
| **资源逆序释放** | 因为后创建的依赖先创建的 |
| **`..` 是左闭右开** | 差一错误的高发区 |
| **切片是复制** | 要视图用 `Span` |
| **空段 ≠ 空格段** | `RemoveEmptyEntries` 只删长度 0 的 |
| **空数组代替 null** | 让调用方少一层判空 |
| **方括号 vs 圆括号** | `new X[n]` 是数组,`new X(n)` 是构造 |
| **"没有进展"就是死锁** | 在这个模型里比找环简单且等价 |
| **被拒绝的请求要留在原地** | 否则模拟会"跳着执行" |
| **不确定性越小越好** | `Ordinal` 比较、`Invariant` 大小写 |

---

# 八、可以继续的方向

| 项目 | 说明 |
|---|---|
| 题二的模板化 | 把"多轮扫描"抽成共用骨架,只让子类实现判定 |
| 资源分配图化简检测死锁 | 指导书思考题:用矩阵运算实现,和"找没有进展"对比 |
| 加测试 | 给 `IsSafe()`、`TryOneClaim()` 加单元测试 |

---

# 九、本机环境提示

- `dotnet run -- <输入文件> [输出文件]`,退出码 0=全部完成,1=死锁,2=输入问题。
- 本机没有 NuGet 包依赖,`dotnet build` 直接可用。
