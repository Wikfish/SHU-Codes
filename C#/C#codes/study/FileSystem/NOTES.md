# C# 笔记 —— 文件系统项目

按实际用到的顺序整理,只记这个项目里真碰过的东西。

---

## `[Flags]` 枚举:权限可以叠加

```csharp
[Flags]
internal enum FilePermission
{
    None  = 0,
    Read  = 1,     // 001
    Write = 2,     // 010
    Exec  = 4,     // 100
}

FilePermission p = FilePermission.Read | FilePermission.Write;   // 3,即 011
```

值必须是 1、2、4、8…… 每一位独立,`|` 才能组合。

判断某一项在不在:

```csharp
p.HasFlag(FilePermission.Read)      // true
(p & FilePermission.Read) != 0      // 等价写法,更快
```

`HasFlag` 内部要做装箱和类型检查,比直接位运算慢。调用不频繁时无所谓,热路径上用手写位运算。

`[Flags]` 还会影响 `ToString()`:有它打印 `"Read, Write"`,没它打印 `"3"`。调试时差别很明显。

---

## `IReadOnlyList<T>` 没有 `IndexOf`

```csharp
public IReadOnlyList<DirectoryEntry> Entries => _entries;
```

这个接口只有 `Count` 和 `this[int]`。**`IndexOf` 在 `IList<T>` 上,`FindIndex` 只有 `List<T>` 自己有。**

声明成 `IReadOnlyList` 是为了不让外部改目录,代价就是这些便利方法都拿不到。

三个出路:

1. 自己写 `for` 循环
2. 在 `Directory` 里加一个 `IndexOf(name)` 方法(推荐,把知识留在内部)
3. 把返回类型改成 `List<T>`(封装就破了)

---

## `BitArray`:一位一个布尔

位示图用它最合适,1024 块只占 128 字节。

```csharp
private readonly BitArray _used = new(Disk.TotalBlocks);   // 默认全 false
```

| 成员 | 说明 |
|---|---|
| `_used[i]` | 读写第 i 位 |
| `_used.Length` | 位数 |
| `_used.SetAll(false)` | 全部置位 |

**默认全是 `false`**,所以"新建出来 = 全盘空闲"是天然的,不需要额外初始化。

`bool[]` 也能做,但一个元素占 1 字节,1024 块就是 1KB —— 位示图的意义就在于省这 8 倍。

---

## `LinkedList<T>` 和节点引用

空闲块链:

```csharp
private readonly LinkedList<int> _free = new();

_free.AddLast(i);          // 挂到链尾
int head = _free.First!.Value;
_free.RemoveFirst();       // 从链头摘,O(1)
_free.Remove(node);        // 按节点删,O(1)
```

**`Remove(node)` 是 O(1)**,因为节点自己知道前后是谁;`Remove(value)` 要先找一遍,是 O(n)。

所以"遍历过程中删除"要用节点版本:

```csharp
LinkedListNode<int>? current = _free.First;

while (current != null)
{
    if (current.Value == target)
    {
        _free.Remove(current);      // 不能写 _free.Remove(target)
        return true;
    }

    current = current.Next;
}
```

**`First` 返回的可能是 `null`**(空链),所以它有 `?` 标注;`current.Next` 也是。

---

## `const` 属于类型,不属于对象

```csharp
internal sealed class OpenFileTable
{
    public const int MaxOpenFiles = 10;
}

OpenFileTable.MaxOpenFiles      // ✅
someInstance.MaxOpenFiles       // ❌ error CS0176
```

```
error CS0176: 无法使用实例引用来访问成员;
              请改用类型名来限定它
```

`const` 是**编译期常量**,用到的地方会被直接替换成字面量 `10`,运行时连字段都不存在。所以"通过对象拿常量"在语义上就没意义。

`static readonly` 不同:运行期初始化,可以放到类型名上访问,也可以通过实例(但那样也会警告)。

```csharp
private static readonly Encoding TextEncoding = Encoding.UTF8;
```

这个用 `static readonly` 而不是 `const`,因为 `Encoding.UTF8` 不是编译期常量。

---

## `out` 参数必须赋值

```csharp
public bool Create(string name, ..., out string message)
{
    message = string.Empty;        // ← 先兜一次

    if (_directory.Find(name) != null)
    {
        message = $"文件{name}已存在";
        return false;
    }
}
```

C# 要求**每条正常返回的路径上都给 `out` 参数赋过值**,否则:

```
error CS0177: 在控件离开当前方法之前,必须对 out 参数"message"赋值
```

在方法开头赋一个默认值,后面就不用每条 `return` 前都想"赋了没有"。

`out` 参数在方法内**必须先赋值才能读**,因为它对调用方来说是"输出",不是"输入"。

---

## `ArgumentOutOfRangeException` 的三种构造

```csharp
throw new ArgumentOutOfRangeException("块号越界");            // ❌ 这是参数名!
throw new ArgumentOutOfRangeException(nameof(block), block, "块号越界");   // ✅
```

第一种写法把说明文字当成了**参数名**,抛出来长这样:

```
指定的参数已超出有效值的范围。
参数名: 块号越界
```

正确写法抛出来:

```
块号越界
参数名: block
实际值是 2000。
```

参数名、实际值、说明三样齐全,调试时一眼看出错在哪。

`nameof(block)` 比手写 `"block"` 好 —— 重命名变量时不会漏改。

---

## `?` 和 `!`:两件相反的事

```csharp
LinkedListNode<int>? current = _free.First;    // 声明"可能是 null"

if (current is null)
{
    return false;
}

current.Value;      // 这里编译器知道它非空,不再警告
```

```csharp
int head = _free.First!.Value;    // 告诉编译器"我保证不为 null"
```

| 符号 | 含义 | 什么时候用 |
|---|---|---|
| `?` | 可能为空 | 真的可能拿到 null |
| `!` | 我保证不为空 | 编译器推不出来,但你已证明过了 |

不加 `!` 又直接声明成非可空类型,会得到:

```
warning CS8600: 将 null 文本或可能的 null 值转换为不可为 null 类型
```

**关键是别把两者混用**:写了 `First!` 又紧接着 `if (x == null)`,读代码的人会困惑 —— 既然不可能是 null,为什么要判?

**`?` 还有个额外好处:判空之后编译器会做流分析**,后面的 `current.Value` 不会再报"可能为 null",也不用再加 `!`。

---

## 字节和字符是两回事

```csharp
"你好".Length                            // 2    ← char 个数
Encoding.UTF8.GetByteCount("你好")        // 6    ← 字节数
Encoding.UTF8.GetBytes("你好").Length     // 6
```

磁盘存的是 `byte[]`,所以:

| 要算什么 | 用哪个 |
|---|---|
| 占多少字节 | `data.Length`(其中 `data = encoding.GetBytes(text)`) |
| 需要几块 | `(data.Length + BlockSize - 1) / BlockSize` |
| 读出来变成字符串 | `encoding.GetString(buffer, 0, count)` |

**`text.Length` 只在"字符数"这件事上有意义**,拿它算大小会把中文算小三倍。

一个汉字在 UTF-8 里占 3 字节,所以 1KB 能放 341 个汉字。

**`Encoding.UTF8` 本身就是单例**,不用 `new UTF8Encoding(false)` 再建一个。

`GetBytes` 不会加 BOM,BOM 只在 `StreamWriter` 那种"写整个流"的场景出现。

---

## `Chunk` 和区间运算符

把一段字节按块大小切开:

```csharp
byte[][] parts = lastData.Chunk(Disk.BlockSize).ToArray();
```

`Chunk` 是 .NET 6 加的,返回 `IEnumerable<byte[]>`。最后一段可能不满,不会补零。

区间运算符切数组:

```csharp
byte[] firstData = data[..divide];      // 前 divide 个
byte[] lastData  = data[divide..];      // 从 divide 开始到末尾
```

**两个都会产生新数组**(复制),不是视图。要视图的话用 `Span<T>`,但这个规模没必要。

`..` 背后的类型是 `Range`,`data[..n]` 等价于 `data.AsSpan(0, n).ToArray()` 这类操作。

---

## switch 的各 case 共享作用域

```csharp
switch (index)
{
    case 0:
        int handle = 1;      // ←
        break;
    case 1:
        int handle = 2;      // ← error CS0136: 重名
        break;
}
```

**整个 switch 是一个作用域**,不是每个 case 一个。同一个名字声明两次会直接报错:

```
error CS0128: 已在此范围定义了名为"a"的局部变量或函数
```

解决办法是给每个 case 加大括号:

```csharp
case 0:
{
    int handle = 1;
    break;
}
```

这样每个 case 有独立作用域,变量名可以重复。本项目 `CommandLoop.Execute` 里八条命令都用了这个写法。

---

## 数组的几个静态方法

| 方法 | 用途 | 在本项目里 |
|---|---|---|
| `Array.Fill(arr, -1)` | 全部填某个值 | 初始化 `_next` 表 |
| `Array.Clear(arr, start, len)` | 清零 | `Disk.ClearBlock` |
| `Array.Copy(src, sIdx, dst, dIdx, n)` | 复制,按**元素**计 | `Disk.Read/Write` |
| `Buffer.BlockCopy(src, sIdx, dst, dIdx, n)` | 复制,按**字节**计 | 等价,`byte[]` 下无差别 |
| `Array.Empty<T>()` | 拿一个空数组 | 分配失败时给 `blocks` |

`Array.Empty<T>()` 返回的是**全局共享的同一个空数组实例**,不会每次都分配。所以"返回空数组"是零开销的。

`Array.Copy` 和 `Buffer.BlockCopy` 对 `byte[]` 结果一样,区别在别的类型:`int[]` 用 `BlockCopy` 时偏移要自己乘 4。

---

## 数块数:切完数一下,别用 Math.Ceiling

本项目里反正要把剩下的数据按块切开,切完直接数段数:

```csharp
byte[][] lastParts = lastData.Length == 0
    ? Array.Empty<byte[]>()
    : lastData.Chunk(Disk.BlockSize).ToArray();

int requireCounts = lastParts.Length;      // 就是这个数
```

只需要块数、不需要切好的段时,用整数除法:

```csharp
int needBlocks = (total + Disk.BlockSize - 1) / Disk.BlockSize;
```

**别用 `Math.Ceiling`:**

```csharp
(int)Math.Ceiling(total / (double)Disk.BlockSize)      // ❌
(int)Math.Ceiling(total / Disk.BlockSize)              // ❌ 更糟
```

第一种要走浮点;第二种更隐蔽 —— `total / Disk.BlockSize` 两个都是 `int`,**先截断了**,再 `Ceiling` 也没救。

---

## `TryParse` 模式

```csharp
if (!int.TryParse(parameters[0], out int handle))
{
    Console.WriteLine($"句柄应该是数字,收到:{parameters[0]}");
    return;
}
```

比 `int.Parse` + `try/catch` 好在:**用户输错是正常情况,不是异常**。用异常处理它会把正常的控制流变成昂贵的展开。

C# 7 起可以在 `if` 条件里直接声明 `out` 变量,不用提前定义。

---

## 不可达代码

```csharp
while (true)
{
    if (...) return;
}

throw new NotImplementedException();    // ← 永远到不了
```

`while (true)` 里只有 `return` 能退出,所以后面那行永远执行不到。编译器不报错(它不分析死代码),但读者会以为还有别的出口。

同类:`void` 方法末尾的 `return;` 也是多余的 —— 不过有人用它标注方法体结束位置,看个人习惯。

---

## 几个踩过的坑(和 C# 有关的部分)

**`List<T>.RemoveAt(i)` 会让后面的元素整体前移。**

开放文件表当初写成 `RemoveAt(handle)`,结果关掉 0 号之后,原来 1 号的记录变成 0 号 —— 用户手里的句柄全乱了。

正确做法是**槽位原地留空**(`_slots[handle] = null`),不要让元素搬家。

**空 `List<T>` 上 `FindIndex(x => x == null)` 返回 -1。**

预填充 10 个 `null` 之后才能"找空槽"。空列表里连槽都没有,当然找不到。

**`ToLower()` 别对整行用。**

`write 0 HelloWorld` 会被改成 `helloworld` 存进文件。命令名大小写不敏感,但**数据不能动** —— 要么只在比较时转,要么只转第一个词。

**`FileSize % BlockSize == 0` 是个特殊状态。**

"末尾"落在下一块的开头,而下一块还没分配。这时候不能往"当前块"写任何东西。

新文件 `FileSize = 0` 也会命中这个条件,但它的起始块已经分配好了 —— 所以要加 `FileSize > 0` 一起判断。
