using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class LinkCheckTests
{
    public static void ModuleBuiltAgainstTheRunningLibraries_ResolvesEverything()
    {
        var report = LinkCheck.Run(typeof(CircuitBreaker).Module);
        Check.True(report.Unresolved.Count == 0, string.Join("; ", report.Unresolved));
        // Core calls into the BCL hundreds of times: a scan that stopped at the first row would resolve almost nothing.
        Check.True(report.Resolved > 100, $"only {report.Resolved} references resolved");
    }

    public static void TestModule_ResolvesEverything_IncludingGenericInstantiations()
    {
        var report = LinkCheck.Run(typeof(LinkCheckTests).Module);
        Check.True(report.Unresolved.Count == 0, string.Join("; ", report.Unresolved));
        Check.True(report.Resolved > 100, $"only {report.Resolved} references resolved");
    }
}
