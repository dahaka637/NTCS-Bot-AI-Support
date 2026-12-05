using BotMedic.Core;

namespace BotMedic.Tests;

/// <summary>Regras de dependência de 02 §3.2.</summary>
public static class ArchitectureTests
{
    private static readonly string[] Bcl = ["System", "mscorlib", "netstandard"];

    public static void Core_ReferencesOnlyBcl()
    {
        foreach (var r in typeof(CircuitBreaker).Assembly.GetReferencedAssemblies())
            Check.True(Bcl.Any(p => r.Name!.StartsWith(p, StringComparison.Ordinal)), $"Core referencia {r.Name}");
    }
}
