using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PrimeSieve.TestRunner;

/// <summary>
/// 不依赖 TestPlatform / testhost 的迷你测试运行器。
/// 直接反射扫描测试程序集,调用 [TestMethod],按 [DataRow] 展开,统计结果。
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        string dllPath = args.Length > 0
            ? args[0]
            : Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..",
                "PrimeSieve.Tests", "bin", "Debug", "net9.0", "PrimeSieve.Tests.dll"));

        if (!File.Exists(dllPath))
        {
            Console.Error.WriteLine($"找不到测试程序集:{dllPath}");
            return 2;
        }

        Assembly asm = Assembly.LoadFrom(dllPath);
        Console.WriteLine($"测试程序集:{asm.GetName().Name}  v{asm.GetName().Version}");
        Console.WriteLine();

        int passed = 0;
        int failed = 0;
        var failures = new List<string>();

        foreach (Type type in asm.GetTypes())
        {
            if (!type.GetCustomAttributes<TestClassAttribute>().Any())
            {
                continue;
            }

            foreach (MethodInfo method in type.GetMethods(
                         BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                if (!method.GetCustomAttributes<TestMethodAttribute>().Any())
                {
                    continue;
                }

                var rows = method.GetCustomAttributes<DataRowAttribute>().ToList();
                var argSets = rows.Count == 0
                    ? new List<object?[]> { Array.Empty<object?>() }
                    : rows.Select(r => r.Data ?? Array.Empty<object?>()).ToList();

                foreach (object?[] callArgs in argSets)
                {
                    string label = $"{method.Name}({string.Join(", ", callArgs)})";

                    try
                    {
                        object? instance = method.IsStatic ? null : Activator.CreateInstance(type);
                        method.Invoke(instance, callArgs);
                        passed++;
                        Console.WriteLine($"[通过] {label}");
                    }
                    catch (TargetInvocationException ex)
                    {
                        failed++;
                        Exception inner = ex.InnerException ?? ex;
                        Console.WriteLine($"[失败] {label}");
                        failures.Add($"{label}\n    {inner.GetType().Name}: {inner.Message}");
                    }
                }
            }
        }

        Console.WriteLine();
        Console.WriteLine($"===== 总计 {passed + failed}  通过 {passed}  失败 {failed} =====");

        if (failures.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("=== 失败详情 ===");
            foreach (string f in failures)
            {
                Console.WriteLine(f);
            }
        }

        return failed == 0 ? 0 : 1;
    }
}
