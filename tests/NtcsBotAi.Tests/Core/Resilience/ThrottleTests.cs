using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class ThrottleTests
{
    public static void FirstEvent_Passes()
    {
        var throttle = new Throttle(intervalSeconds: 5);
        Check.True(throttle.TryPass("a", 0, out var suppressed));
        Check.Equal(0, suppressed);
    }

    public static void RepeatWithinInterval_IsSuppressed()
    {
        var throttle = new Throttle(5);
        throttle.TryPass("a", 0, out _);
        Check.False(throttle.TryPass("a", 4.9, out _));
    }

    public static void AfterInterval_PassesAndReportsSuppressedCount()
    {
        var throttle = new Throttle(5);
        throttle.TryPass("a", 0, out _);
        throttle.TryPass("a", 1, out _);
        throttle.TryPass("a", 2, out _);
        Check.True(throttle.TryPass("a", 5, out var suppressed));
        Check.Equal(2, suppressed);
    }

    public static void Keys_AreIndependent()
    {
        var throttle = new Throttle(5);
        throttle.TryPass("a", 0, out _);
        Check.True(throttle.TryPass("b", 1, out _));
    }
}
