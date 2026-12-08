using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class CircuitBreakerTests
{
    public static void TwentyFailuresInWindow_DoNotTrip()
    {
        var breaker = new CircuitBreaker(limit: 20, windowSeconds: 60);
        for (var i = 0; i < 20; i++) Check.False(breaker.RecordFailure(i), $"tripped on failure {i + 1}");
    }

    public static void TwentyFirstFailureInWindow_Trips()
    {
        var breaker = new CircuitBreaker(20, 60);
        for (var i = 0; i < 20; i++) breaker.RecordFailure(i);
        Check.True(breaker.RecordFailure(20));
    }

    public static void ExpiredFailures_LeaveTheWindow()
    {
        var breaker = new CircuitBreaker(20, 60);
        for (var i = 0; i < 20; i++) breaker.RecordFailure(0);
        Check.False(breaker.RecordFailure(60), "the failures from t=0 should have left the window by now");
    }
}
