using System.Reflection;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// Runs every <see cref="FactAttribute"/> method in this assembly and reports it in the same shape as the
/// probe: one line per check, and an exit code that says whether anything failed.
/// </summary>
internal static class Program
{
    private static int Main()
    {
        var passed = 0;
        var failed = 0;

        foreach (var type in Types())
        {
            var tests = type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.GetCustomAttribute<FactAttribute>() != null)
                .OrderBy(method => method.Name, StringComparer.Ordinal)
                .ToList();

            if (tests.Count == 0)
                continue;

            Console.WriteLine(type.Name);

            foreach (var test in tests)
            {
                try
                {
                    test.Invoke(Activator.CreateInstance(type), null);
                    Console.WriteLine("  ok   " + test.Name);
                    passed++;
                }
                catch (TargetInvocationException exception)
                {
                    var inner = exception.InnerException ?? exception;
                    Console.WriteLine("  FAIL " + test.Name + "  " + inner.GetType().Name + ": " + inner.Message);
                    failed++;
                }
            }
        }

        Console.WriteLine();
        Console.WriteLine(failed == 0
            ? $"{passed} checks passed"
            : $"{failed} check(s) failed, {passed} passed");

        return failed == 0 ? 0 : 1;
    }

    private static IEnumerable<Type> Types() =>
        typeof(Program).Assembly
            .GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.Namespace == typeof(Program).Namespace)
            .OrderBy(type => type.Name, StringComparer.Ordinal);
}
