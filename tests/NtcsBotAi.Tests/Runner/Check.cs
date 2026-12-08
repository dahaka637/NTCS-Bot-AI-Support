namespace NtcsBotAi.Tests;

/// <summary>Suite assertions. A failure throws <see cref="CheckException"/>; <see cref="Skip"/> counts the test as skipped.</summary>
public static class Check
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition) throw new CheckException(message ?? "expected true");
    }

    public static void False(bool condition, string? message = null)
    {
        if (condition) throw new CheckException(message ?? "expected false");
    }

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new CheckException(message ?? $"expected {expected}, got {actual}");
    }

    public static void Near(float expected, float actual, float tol = 0.001f)
    {
        if (MathF.Abs(expected - actual) > tol) throw new CheckException($"expected {expected} ± {tol}, got {actual}");
    }

    public static void Null(object? value)
    {
        if (value is not null) throw new CheckException($"expected null, got {value}");
    }

    public static void NotNull(object? value)
    {
        if (value is null) throw new CheckException("expected non-null");
    }

    /// <summary>Stops a test that depends on the environment; the runner counts it as SKIPPED, with the reason.</summary>
    public static void Skip(string reason) => throw new SkipException(reason);
}

/// <summary>Assertion failure.</summary>
public sealed class CheckException(string message) : Exception(message);

/// <summary>Test skipped because it depends on the environment.</summary>
public sealed class SkipException(string reason) : Exception(reason);
