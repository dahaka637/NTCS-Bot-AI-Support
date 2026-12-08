namespace NtcsBotAi.Core;

/// <summary>
/// Prognóstico sem tratamento (03 §2.6), calculado pelo perfil: quanto tempo até a morte e quanto o primeiro socorro
/// leva para reverter a causa. Expectante: morre antes de dar tempo de reverter; atende depois dos recuperáveis.
/// </summary>
public sealed record Prognosis(float SecondsToDeath, float ReversalSeconds)
{
    /// <summary>Sem relógio de morte correndo.</summary>
    public static readonly Prognosis Stable = new(float.PositiveInfinity, 0);

    public bool Expectant => SecondsToDeath < ReversalSeconds;
}
