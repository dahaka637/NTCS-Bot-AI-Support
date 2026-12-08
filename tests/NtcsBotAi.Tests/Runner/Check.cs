namespace NtcsBotAi.Tests;

/// <summary>Asserções da suíte. Uma falha lança <see cref="CheckException"/>; <see cref="Skip"/> conta o teste como ignorado.</summary>
public static class Check
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition) throw new CheckException(message ?? "esperado verdadeiro");
    }

    public static void False(bool condition, string? message = null)
    {
        if (condition) throw new CheckException(message ?? "esperado falso");
    }

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new CheckException(message ?? $"esperado {expected}, obtido {actual}");
    }

    public static void Near(float expected, float actual, float tol = 0.001f)
    {
        if (MathF.Abs(expected - actual) > tol) throw new CheckException($"esperado {expected} ± {tol}, obtido {actual}");
    }

    public static void Null(object? value)
    {
        if (value is not null) throw new CheckException($"esperado null, obtido {value}");
    }

    public static void NotNull(object? value)
    {
        if (value is null) throw new CheckException("esperado não nulo");
    }

    /// <summary>Interrompe um teste que depende do ambiente; o runner o conta como IGNORADO, com o motivo.</summary>
    public static void Skip(string reason) => throw new SkipException(reason);
}

/// <summary>Falha de asserção.</summary>
public sealed class CheckException(string message) : Exception(message);

/// <summary>Teste ignorado por depender do ambiente.</summary>
public sealed class SkipException(string reason) : Exception(reason);
