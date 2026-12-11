# 死锁观察与避免

操作系统实验二。实现了两道题:

1. **银行家算法** —— 按指导书图 2.1(主控)、2.2(死锁处理)、2.3(safe 函数)实现,可以选择是否启用防止死锁,用来对比死锁的形成与避免。
2. **有序资源使用法** —— 资源按紧缺程度编号,进程必须按递增次序申请,违反次序的请求直接拒绝。

## 运行

输入从文件读,结果同时写屏幕和文件。

```powershell
dotnet run -- <输入文件> [输出文件]
```

例:

```powershell
dotnet run -- samples/banker-prevent.txt result.txt
dotnet run -- samples/ordered.txt
```

第二个参数省略时只输出到屏幕。退出码 0 表示全部进程正常结束,1 表示发生死锁,2 表示输入有问题。

## 题一:输入格式

照指导书示例:

```
OPTION =0
CLAIM OF PROCESS 1 IS: 5 1 -1 0
CLAIM OF PROCESS 2 IS: 5 1 -1 0
CLAIM OF PROCESS 3 IS: 5 1 -1 0
MAXCLAIM OF PROCESS 1 IS: 6
MAXCLAIM OF PROCESS 2 IS: 6
MAXCLAIM OF PROCESS 3 IS: 6
```

- `OPTION =0` 启用防止死锁,`=1` 不启用
- 请求序列里每个数字:**正数是申请,负数是释放,0 是终止**
- `MAXCLAIM` 是该进程的最大需求量

固定 3 个进程共享 10 个资源。

## 题一:输出格式

```
THE SYSTEM ALLOCTION PROCESS IS AS FOLLOWS:
PROCESS CLAIM ALLOCATION REMAINDER
(1)1 5 5 5
RESOURCE IS ALLOCATED TO PROCESS 1
(2)2 5 0 5
IF ALLOCATED,DEADLOCK MAY OCCUR
```

每行是 `(序号)进程号 申请量 已分配 剩余`,下一行是处理结果:

| 输出 | 含义 |
|---|---|
| `RESOURCE IS ALLOCATED TO PROCESS n` | 安全,已分配 |
| `IF ALLOCATED,DEADLOCK MAY OCCUR` | 不安全,已撤回(启用防止死锁时) |
| `IF ALLOCATED,DEADLOCK MAY OCCUR, RESOURCE IS ALLOCATED ANYWAY` | 不安全,但仍然分配(不启用时) |
| `THE REMAINDER IS LESS THAN PROCESS n CLAIMS` | 剩余资源不够 |
| `CLAIM EXCEEDS MAXIMUM CLAIM` | 申请量超过最大需求量 |
| `PROCESS n HAS FINISHED, RETURN ITS RESURSE` | 进程结束,归还资源 |

## 题二:输入格式

```
RESOURCE TOTALS = 2 3 4
CLAIM OF PROCESS 1 IS: 1:1 2:2 3:1 0
CLAIM OF PROCESS 2 IS: 1:2 2:1 3:2 0
CLAIM OF PROCESS 3 IS: 1:1 2:2 3:3 0
```

- `RESOURCE TOTALS` 依次是 R1、R2、R3 的数量
- 每个请求写成 `类:数量`,如 `2:1` 是申请一个 R2;负数表示释放;单独一个 `0` 表示终止

## 样例文件

| 文件 | 内容 |
|---|---|
| `samples/banker-prevent.txt` | 题一,OPTION=0,能全部跑完 |
| `samples/banker-deadlock.txt` | 题一,OPTION=1,同样的申请序列会死锁 |
| `samples/ordered.txt` | 题二,正常按序申请,全部完成 |
| `samples/ordered-violation.txt` | 题二,进程 1 先要 R2 再要 R1,触发违规 |

前两个文件除了 `OPTION` 之外内容完全相同,可以直接对比两种结果。

## 代码结构

| 文件 | 内容 |
|---|---|
| `Program.cs` | 入口,读输入文件、判断题目类型、分派 |
| `BankerSimulator.cs` | 题一:银行家算法 |
| `OrderedResourceSimulator.cs` | 题二:有序资源使用法 |
| `OutputSink.cs` | 屏幕加文件的输出通道,以及输入行解析 |
