# PrimeSieve 学习笔记

学习 C# 语法的过程笔记。项目本身是一个「多级递归筛」——用同一套筛选逻辑逐层算出
下一层所需的筛子素数,最内层退化为硬编码的 2、3、5、7、11、13。

## 项目结构

```
PrimeSieve\
├── PrimeSieve.sln
├── NuGet.config                    包源与包目录配置
├── README.md                       项目说明
├── NOTES.md                        本文件
├── PrimeSieve\                     主程序集(算法 + 入口)
│   ├── Primes.cs                   算法
│   ├── Program.cs                  入口
│   └── PrimeSieve.csproj
├── PrimeSieve.Tests\               测试程序集
│   ├── PrimesTests.cs              单元测试
│   ├── MSTestSettings.cs           程序集级并行设置
│   └── PrimeSieve.Tests.csproj
└── PrimeSieve.TestRunner\          备用运行器(不依赖 testhost)
    └── Program.cs
```

---

# 一、类型与声明

| 知识点 | 说明 |
|---|---|
| `internal` | 可见性 = **同一个程序集内**;顶层类型(直接写在 namespace 里)只能用 `public` 或 `internal` |
| `public` / `private` | 无限制 / 仅本类型内部 |
| 可见性阶梯 | `private` ⊂ `internal` ⊂ `public`;「程序集边界」和「类型边界」是两个独立维度 |
| 有效可访问性 | `public` 成员的有效可见性被外层类型截断;`internal` 类里的 `public` 方法实际等于 `internal` |
| CS0051 规则 | `public` 成员不能在签名里暴露更小可见性的类型(除非宿主类型本身就是 `internal`) |
| `static class` | 不能实例化、所有成员必须静态 → 纯工具类 |
| `struct` vs `class` | **值类型 vs 引用类型**;`new` 对两者含义不同 |
| `new` 的真实含义 | 只是「调用构造函数」,**不一定分配堆内存**;struct 的 `new` 实测 0 字节分配 |
| `record struct` | 自动生成:主构造函数、位置属性、值相等(`Equals`/`==`/`GetHashCode`)、`ToString`、`Deconstruct`、`with` |
| `record` 生成差异 | `record class` 属性是 `init`-only;`record struct` 属性是 `get; set`;**只有 `readonly` 能锁住 struct** |
| 位置参数 → 位置属性 | 括号里按顺序写的参数,同时生成为同名属性;顺序决定含义 |
| `init` vs `set` | 只在构造时(或对象初始化器)可赋值 vs 随时可改 |
| `readonly`(字段) | 只能赋值一次;**锁「引用」,不锁「内容」** |
| `readonly`(类型) | 所有字段+成员只读,核心收益是**避免防御性拷贝** |
| `readonly`(成员) | 声明「该方法不修改 this」,精确授权零拷贝 |
| `const` vs `static readonly` | 编译期常量(仅基元/`string`)vs 运行期初始化(任意类型) |
| `const` 的坑 | 值会被**内联到调用方**;跨程序集改了不生效,必须重编译 |
| `const` 不能用于数组 | 大括号初始化不是常量表达式(CS0133) |
| `sealed` | 禁止继承 |
| `record` 不能重定义 `==` | 编译器已生成 `op_Equality`,自己写会报 CS0111;只能改 `Equals` |

---

# 二、可见性与可空性

| 知识点 | 说明 |
|---|---|
| `InternalsVisibleTo` | 给指定外部程序集开 internal 后门;业界共识是**只给测试项目** |
| 可空引用类型 `string?` | 明确「这个值可能是 null」;不带 `?` 就是「绝不为 null」的承诺 |
| `?` 的本质 | **编译期约定**,不是运行时检查。撒谎就在运行期 `NullReferenceException` |
| 反射能穿透一切 | `internal`/`private` 都挡不住反射,所以它不是安全边界 |

---

# 三、变量与表达式

| 知识点 | 说明 |
|---|---|
| `var` | 编译期类型推断(≈ C++ `auto`),**必须带初始值**;不能用于字段/参数/返回值 |
| `out` 参数 | 方法的「输出通道」;调用处可内联声明变量,作用域是整个外层块 |
| `out` 的保证 | 编译器只保证「方法返回前一定赋值」,不保证赋什么值 |
| 具名实参 `FromBase: true` | 按参数名传值,提升可读性;通常写在位置实参之后 |
| 三元运算符 `? :` | **表达式**(有值),能放在 `=` 右边;`if` 是语句,不能 |
| `?.` 空条件运算符 | 左边为 null 就跳过整条表达式,不抛异常 |
| `^1` 从末尾索引 | `^1` = 最后一个,`^k` = `Length - k`;`^0` 会越界 |
| 数组初始化三种写法 | `int[] a = {...}`(声明处)、`a = new[]{...}`、`a = new int[]{...}`;**单独的 `a = {...}` 非法(CS1525)** |
| 隐式类型数组 | `new[] {1,2,3}` 由元素推断类型;**不是**「匿名类型」 |
| 匿名类型 | `new { Name = "x" }`(没有方括号),编译器生成的 `<>f__AnonymousType...` |

---

# 四、字符串

| 知识点 | 说明 |
|---|---|
| 字符串内插 `$"..."` | `{}` 里可放任意表达式;没有 `$` 时花括号是普通字符 |
| 格式说明符 | `{x:N0}` 千分位、`{x:F1}` 一位小数、`{x:P1}` 百分比 |
| 对齐 | `{x,8}` 右对齐,`{x,-8}` 左对齐 |
| 转义 | `{{` `}}` 输出字面大括号 |
| `string` 不可变 | 每次「修改」都产生新字符串 |
| `StringBuilder` | 可变缓冲区,循环拼接必用(实测 20000 行:173ms → 0.2ms) |
| `StringBuilder` 容量 | `new StringBuilder(容量)` 预分配,避免中途扩容 |
| `string.Join` | 把集合用分隔符连成一个字符串 |
| 重定向慢 | PowerShell 的 `>` 会把输出耗时从 18ms 虚报成 4s,测性能要用 `cmd /c` |

---

# 五、集合与 LINQ

| 知识点 | 说明 |
|---|---|
| `List<T>` | 动态数组;`Count` 是元素数,`Capacity` 是底层容量 |
| `List<T>.ToArray()` | 实例方法,复制成新数组(**不是** LINQ) |
| `IEnumerable` | 「可以逐个遍历」的接口;只能读一遍,不知道个数 |
| `ICollection` | `IEnumerable` 的升级版,多了 `Count`、`CopyTo` |
| 泛型 vs 非泛型接口 | `ICollection` 和 `ICollection<T>` 是两个不同接口 |
| LINQ | 一组作用于 `IEnumerable<T>` 的**扩展方法**(`System.Linq`) |
| `Select` | 把每个元素**映射**成新值;数量不变 |
| `Skip` | 跳过前 N 个;数量变少 |
| `Where` | 按条件过滤;数量变少(本项目未用) |
| 惰性求值 | `Select`/`Skip` 返回「查询对象」,**不执行**;每次遍历都重算 |
| 物化 | `ToArray()`/`ToList()` 才真正执行并固化成数据 |
| 扩展方法本质 | 静态方法,第一个参数(`this`)是被扩展的对象 |
| `CollectionAssert` 为什么拒收 LINQ 结果 | 参数要 `ICollection`,而 LINQ 返回的迭代器不是 |

---

# 六、委托与 lambda

| 知识点 | 说明 |
|---|---|
| `Action<T>` / `Func<T>` | 内置委托类型:无返回值 / 有返回值 |
| lambda `x => x.Prop` | 「给我 x,返回 x.Prop」;是**值**,不是调用 |
| lambda 惰性 | `() => Foo()` 只描述调用,**不执行**;交给别人决定何时执行 |
| 方法组 | `trace.Add`、`ReportLevel` 直接当委托传 |
| `?.Invoke()` | 因为 `?.` 后必须跟成员名(不能写 `onLevel?.(...)`),所以必须显式 `Invoke` |
| 委托调用三种写法 | `f(x)` / `f.Invoke(x)` / `f?.Invoke(x)` |
| 逆变 | `Action<object>` 可以当 `Action<SubType>` 用 |
| 类型系统的保护 | 把「调用结果」当委托传会 CS1503 —— 这类错误根本写不出来 |

---

# 七、异常与断言

| 知识点 | 说明 |
|---|---|
| `ThrowIfNegative` 守卫 | 一行完成「检查 + 抛异常」,参数名自动带上 |
| 守卫子句 | 在方法开头挡掉非法输入,后面的逻辑就不必再检查 |
| `try/catch` 的边界 | 只能捕获 **try 块内**发生的异常 |
| `Assert.AreEqual(期望, 实际)` | 顺序是「期望, 实际」 |
| `Assert.IsTrue(条件, 消息)` | 默认消息信息量很低,建议带自定义消息 |
| `Assert.Fail(消息)` | 主动让测试失败 |
| `Assert.ThrowsException<T>(动作)` | 要传**动作**而非结果,才能把调用包进 try |
| `CollectionAssert.AreEqual` | 参数是 `ICollection`;逐元素比较,**顺序敏感** |
| `AreEquivalent` | 顺序无关的比较 |
| 断言失败即中断 | 同一方法里后续断言不会执行 |

---

# 八、特性(Attribute)

| 知识点 | 说明 |
|---|---|
| 特性是什么 | 贴在代码上的**元数据**,编译进 dll,运行时可读 |
| 名字 → 类型 | `[Obsolete]` 对应 `System.ObsoleteAttribute`;**同名但不同命名空间无效**(实测) |
| 谁读决定用途 | 编译器读 `[Obsolete]`,测试框架读 `[TestClass]`,**没人读就毫无效果** |
| 参数 | 构造参数 + 具名参数;`Attribute` 后缀可省略 |
| 自定义特性 | 继承 `Attribute` 的类;用反射 `GetCustomAttribute<T>()` 读 |
| `[assembly: ...]` | 贴在程序集上的特性,如 `InternalsVisibleTo`、`Parallelize` |

---

# 九、测试机制

| 知识点 | 说明 |
|---|---|
| 两阶段 | 先**发现**(扫描 + 展开成用例清单),再**执行**(遍历清单) |
| 用例 = 方法 + 一组参数 | 有 N 个 `[DataRow]` → N 个用例;没有 → 1 个用例 |
| 每个用例新实例 | 框架每个用例新建一次测试类实例,保证隔离 |
| 重复 `DataRow` 不去重 | 写了 3 个一样的,就是 3 个用例 |
| `dotnet test` | 命令行跑测试;退出码 0 = 全部通过 |
| testhost | 测试宿主进程;本机因无法打开父进程句柄而崩溃(TESTRUNABORT) |
| 备用运行器 | `dotnet run --project PrimeSieve.TestRunner` |

---

# 十、常用 BCL 类型 / API

| 知识点 | 说明 |
|---|---|
| `Console.Out` / `Console.Error` | **stdout** 放数据,**stderr** 放诊断 → 重定向互不干扰 |
| `Stopwatch` | 计时器;`Elapsed.TotalMilliseconds` |
| `Math.Sqrt` + 强转 | 返回 `double`;`(int)` 截断,`(long)` 防溢出 |
| `ArgumentOutOfRangeException` | 参数越界的标准异常类型 |
| `ReferenceEquals` | 判断是不是同一个对象 |
| `GC.GetAllocatedBytesForCurrentThread` | 测量堆分配,可验证 struct 零分配 |
| `Parse` / `TryParse` | 字符串转数值;`Try` 版用返回值报成败,不抛异常 |
| `Convert.ToInt32` | 更宽容的转换(**四舍五入**),而强转是**截断** |
| `int` / `string` 的真正类型名 | `System.Int32` / `System.String`(关键字是别名) |

---

# 十一、思维模型(比语法条目更重要)

| 认知 | 内容 |
|---|---|
| **`new` ≠ 堆分配** | 取决于类型是 class 还是 struct;`new` 只是「调用构造函数」 |
| **没有「临时对象何时回收」** | struct 是值,不存在回收;class 由 GC 不定时回收 |
| **struct 不一定在栈上** | 内联在「被声明的地方」:局部变量在栈,类字段/数组元素在堆 |
| **可见性管「契约」,不管「安全」** | 反射全能穿透;`internal` 是设计约束 |
| **`public` 是承诺,`internal` 是自由** | 承诺的范围由「别人已经写下的代码」决定 |
| **特性只贴标签,读者才做事** | 同一个标签,没人读就毫无作用 |
| **惰性 vs 物化** | 查询对象 ≠ 数据;需要数据就 `ToArray()` |
| **`internal` 是 C# 多出来的一档** | C++ 只有类内/文件内/无限制,C# 加了「程序集内」 |
| **C# 的 class ≈ C++ 的指针** | 引用语义;值语义要用 struct |
| **C# 没有析构函数** | 资源释放靠 `IDisposable` + `using`,内存靠 GC |

---

# 十二、尚未覆盖的内容

| 项目 | 说明 |
|---|---|
| `PrimeSieve/PrimeSieve.csproj` | 项目配置、`InternalsVisibleTo` 的实物位置 |
| `PrimeSieve.Tests/PrimeSieve.Tests.csproj` | `PackageReference`、全局 `<Using>` |
| `MSTestSettings.cs` | 一行程序集级特性 `[assembly: Parallelize]` |
| `NuGet.config` | 包源与包目录(README 已解释原理) |
| `PrimeSieve.sln` | 解决方案文件结构 |
| **`BitArray` 实验** | 把 `bool[]` 换成 `BitArray`,实测时间与内存差异(待做) |

---

# 十三、本机环境注意事项

1. **nuget.org 连不上**:.NET 走 Schannel,TLS 握手失败。`NuGet.config` 只启用
   Visual Studio 自带的离线包源,MSTest 版本因此固定为 3.1.1。
2. **包目录固定在 `.nuget-packages`**:由 `NuGet.config` 的 `globalPackagesFolder` 指定。
3. **方案级 `dotnet build PrimeSieve.sln` 会静默失败**(0 错误但退出码 1):按项目分别构建。
4. **`dotnet new` 写模板缓存会被拦**:需要先把 `DOTNET_CLI_HOME` 指到可写目录。
5. **`dotnet test` 在本机跑不了**:testhost 要打开父进程句柄,被拒绝 → `TESTRUNABORT`。
   用 `PrimeSieve.TestRunner` 替代。

---

# 十四、附录:`BitArray` 对照实验(实测数据)

把 `SieveLevel` 里的 `bool[] composite` 换成 `BitArray`,其余代码一行不动,
结果一致(31 个测试全通过,π(10⁸) = 5,761,455 也对)。唯一改动是那一行声明。

## 实测「筛选耗时」

| N | `bool[]` | `BitArray` | 结论 |
|---|---|---|---|
| 10³ | 0.7 ms | 0.9 ms | `BitArray` 慢 ~29% |
| 10⁵ | 1.1 ms | 1.2 ms | 慢 ~9%(绝对值太小,噪声为主) |
| 10⁷ | 28.7 ms | 37.1 ms | 慢 ~29% |
| **10⁸** | 基准 | — | **`BitArray` 快 ~16%** ← 拐点在此区间 |

## 解读

`bool[]` 占用的字节数 ≈ `N / 2`(因为表长 `count = (N-1)/2`):

| N | `bool[]` 大小 | 与 L3(通常 8~32 MB)的关系 |
|---|---|---|
| 10⁷ | 4.8 MB | **装得下** → 不产生缓存缺失 |
| 10⁸ | 48 MB | **装不下** → 大量缓存缺失 |

- **装得下时**:两者都在缓存里,纯拼指令数 → `BitArray` 的位运算(读-改-写 4 字节)反而吃亏
- **装不下时**:`bool[]` 每次访问都可能去内存,8 倍的字节量变成 8 倍的访存等待 → `BitArray` 反超

## 可用的经验公式

> **拐点大致在 `N ≈ 2 × L3 容量(字节)`**,因为 `bool[]` 的大小约为 `N/2` 字节。

例如 L3 = 16 MB → 拐点 N ≈ 3200 万;L3 = 32 MB → 拐点 N ≈ 6400 万。

## 工程结论

1. **没有"绝对更快"的数据结构**,只有"在什么规模下更快"
2. 小规模选 `bool[]`(简单直接);大规模(超出缓存)选 `BitArray`(省内存 + 缓存友好)
3. 规模再大(如 10⁹)时,`bool[]` 要 477 MB,可能直接 OOM —— 那就没得选
4. 关键是:**先测量,再论证**。这次实测推翻了"小规模更快、大规模也可能更快"的模糊猜测,
   给出了明确的拐点

## 最终取舍

项目最终保留 **`bool[]`** 版本,理由:

- 本项目默认的 N = 10⁶,远在拐点以下 → `bool[]` 更快(实测 10⁷ 仍是 `bool[]` 领先 29%)
- 代码更简单,不需要 `using System.Collections`
- `BitArray` 的实现在 `Primes.cs` 第 160 行的注释里保留,改一行即可切换

如果以后要做 10⁸ 以上的规模,应该换成 `BitArray`。


