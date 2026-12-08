using System.Reflection;

namespace NtcsBotAi.Tests;

/// <summary>
/// Descobre as classes estáticas públicas terminadas em <c>Tests</c> e roda os métodos estáticos públicos sem parâmetros.
/// A última linha é <c>N testes, F falhas, I ignorados</c>, e o código de saída é F.
/// </summary>
public static class TestRunner
{
    /// <param name="args">Opcional: filtro, uma substring de <c>Classe.Metodo</c>.</param>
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

        // Filtro sem correspondência é erro: um nome digitado errado não pode passar como "0 falhas".
        if (tests.Count == 0)
        {
            Console.WriteLine($"Nenhum teste corresponde a \"{filter}\".");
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
                Console.WriteLine($"IGNORADO {name}: {skip.Message}");
            }
            catch (TargetInvocationException e)
            {
                failed++;
                Console.WriteLine($"FALHOU {name}: {e.InnerException?.GetType().Name}: {e.InnerException?.Message}");
            }
        }

        Console.WriteLine($"{tests.Count} testes, {failed} falhas, {skipped} ignorados");
        return failed;
    }
}
