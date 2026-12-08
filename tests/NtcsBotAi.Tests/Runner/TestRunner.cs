using System.Reflection;

namespace NtcsBotAi.Tests;

/// <summary>
/// Discovers the public static classes ending in <c>Tests</c> and runs the public static methods without parameters.
/// The last line is <c>N tests, F failures, I skipped</c>, and the exit code is F.
/// </summary>
public static class TestRunner
{
    /// <param name="args">Optional: filter, a substring of <c>Class.Method</c>.</param>
    public static int Run(string[] args)
    {
        var filter = args.Length > 0 ? args[0] : "";
        var tests = typeof(TestRunner).Assembly.GetTypes()
            .Where(t => t.IsPublic && t.IsAbstract && t.IsSealed && t.Name.EndsWith("Tests", StringComparison.Ordinal))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.GetParameters().Length == 0 && m.ReturnType == typeof(void))
                .Select(m => (Name: $"{t.Name}.{m.Name}", Method: m)))
            .Where(x => x.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .ToList();

        // A filter with no match is an error: a mistyped name must not pass as "0 failures".
        if (tests.Count == 0)
        {
            Console.WriteLine($"No test matches \"{filter}\".");
            return 1;
        }

        int failed = 0, skipped = 0;
        foreach (var (name, method) in tests)
        {
            try
            {
                method.Invoke(null, null);
            }
            catch (TargetInvocationException e) when (e.InnerException is SkipException skip)
            {
                skipped++;
                Console.WriteLine($"SKIPPED {name}: {skip.Message}");
            }
            catch (TargetInvocationException e)
            {
                failed++;
                Console.WriteLine($"FAILED {name}: {e.InnerException?.GetType().Name}: {e.InnerException?.Message}");
            }
        }

        Console.WriteLine($"{tests.Count} tests, {failed} failures, {skipped} skipped");
        return failed;
    }
}
