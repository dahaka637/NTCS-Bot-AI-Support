using Barotrauma;
using System.Collections;
using System.Reflection;

namespace NtcsBotAi;

/// <summary>
/// Sonda só-leitura do Neurotrauma CS (ADR-0011). Lê por reflexão a configuração do NT
/// (<c>Neurotrauma.NTConfig.Entries</c>) e confere a forma do registro de humanos (<c>Neurotrauma.NTHuman.NTHumans</c>).
/// Qualquer falha deixa a sonda em modo heurístico, com o motivo; nunca lança para fora.
/// </summary>
internal sealed class NtProbe : IMedicalRuntimeProbe
{
    /// <summary>Padrão do NT: <c>NT_UpdateInterval_High</c> = 120 ticks.</summary>
    private const float DefaultIntervalSeconds = 2f;

    private const double TicksPerSecond = 60;

    private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

    private FieldInfo? entriesField;
    private FieldInfo? entryValueField;
    private string heuristicReason = "ainda não procurou o Neurotrauma";

    internal static NtProbe Create()
    {
        var probe = new NtProbe();
        probe.Discover();
        return probe;
    }

    public string Mode => entriesField is null ? ProbeModes.Heuristic : ProbeModes.Reflection;

    /// <summary><c>NT_Calculations</c>: o processamento fisiológico do NT está ligado.</summary>
    public bool? CalculationsEnabled => Read("NT_Calculations") as bool?;

    public bool ProcessingKnown => Mode == ProbeModes.Reflection && CalculationsEnabled == true;

    public bool? VanillaSkillCheck => Read("NT_vanillaSkillCheck") as bool?;

    public float UpdateIntervalSeconds
    {
        get
        {
            var ticks = Math.Round(Read("NT_UpdateInterval_High") switch
            {
                float f => f,
                double d => d,
                int i => i,
                _ => double.NaN,
            });
            return double.IsFinite(ticks) && ticks > 0 ? (float)(ticks / TicksPerSecond) : DefaultIntervalSeconds;
        }
    }

    public IReadOnlyList<string> DiagnosticLines() => Mode == ProbeModes.Heuristic
        ? [$"sonda: {ProbeModes.Heuristic} ({heuristicReason})"]
        :
        [
            $"sonda: {ProbeModes.Reflection}",
            $"NT_Calculations: {Show(CalculationsEnabled)}",
            $"NT_vanillaSkillCheck: {Show(VanillaSkillCheck)}",
            $"intervalo do NT: {UpdateIntervalSeconds:0.##} s",
        ];

    public void RetryIfHeuristic()
    {
        if (Mode == ProbeModes.Reflection) return;
        Discover();
        if (Mode == ProbeModes.Reflection) Log.Info("sonda", "Neurotrauma encontrado: sonda em reflexão");
    }

    private void Discover()
    {
        entriesField = null;
        entryValueField = null;
        try
        {
            // O mais recente vence: o LuaCs pode recarregar o NT num assembly novo.
            Assembly? nt = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetType("Neurotrauma.NTConfig") is not null && assembly.GetType("Neurotrauma.NTHuman") is not null)
                    nt = assembly;
            if (nt is null)
            {
                heuristicReason = "o C# do Neurotrauma ainda não carregou";
                return;
            }

            // NTHumans indexado pelo nosso Character prova que o NT usa os mesmos tipos do jogo.
            var humans = nt.GetType("Neurotrauma.NTHuman")!.GetField("NTHumans", PublicStatic)?.FieldType;
            if (humans is not { IsGenericType: true } || humans.GetGenericArguments()[0] != typeof(Character))
            {
                heuristicReason = "NTHuman.NTHumans com forma inesperada";
                return;
            }

            var entries = nt.GetType("Neurotrauma.NTConfig")!.GetField("Entries", PublicStatic);
            var value = nt.GetType("Neurotrauma.ConfigEntry")?.GetField("Value", BindingFlags.Public | BindingFlags.Instance);
            if (entries?.GetValue(null) is not IDictionary || value is null)
            {
                heuristicReason = "NTConfig.Entries com forma inesperada";
                return;
            }

            entriesField = entries;
            entryValueField = value;
        }
        catch (Exception ex)
        {
            // Esperado se o NT mudar: a sonda cai para heurística com o motivo visível no status (ADR-0011).
            heuristicReason = $"{ex.GetType().Name}: {ex.Message}";
            entriesField = null;
            entryValueField = null;
        }
    }

    /// <summary>Valor da entrada <paramref name="key"/> da configuração do NT; <c>null</c> se ausente ou ilegível.</summary>
    private object? Read(string key) =>
        entriesField?.GetValue(null) is IDictionary entries && entries.Contains(key) && entries[key] is { } entry
            ? entryValueField?.GetValue(entry)
            : null;

    private static string Show(bool? value) => value?.ToString() ?? "desconhecido";
}
