namespace NtcsBotAi.Core;

/// <summary>
/// "Nada acionável" visto por um socorrista vale para quem não sabe mais que ele (02 §6.5): a falta de item é do submarino,
/// não de quem olhou. Sem isto, os médicos se revezavam: cada um ia até o paciente, não achava nada e ia embora.
/// Tempo em segundos de jogo, sempre por parâmetro.
/// </summary>
public sealed class NothingActionableBoard
{
    /// <summary>Por quanto tempo o paciente fica fora do despacho para quem não sabe mais.</summary>
    public const double TtlSeconds = 30;

    /// <summary>Quem tem mais que isto de skill médica acima do que olhou ainda tenta (pode passar no teste de risco).</summary>
    public const float SkillMargin = 10;

    private readonly Dictionary<int, (double Until, float Skill, string[] Missing)> marks = new();

    /// <param name="missingItems">Itens que faltaram a quem olhou: quem carrega algum deles ainda tenta (o item com outro vivo é
    /// invisível para quem marcou).</param>
    public void Mark(int patientId, float skill, double now, IReadOnlyCollection<string>? missingItems = null)
    {
        var valid = marks.TryGetValue(patientId, out var m) && now < m.Until;
        marks[patientId] = (now + TtlSeconds, valid ? Math.Max(m.Skill, skill) : skill, [.. (valid ? m.Missing : []).Union(missingItems ?? [])]);
    }

    public bool Excludes(int patientId, float skill, double now, Func<string, bool>? carries = null) =>
        marks.TryGetValue(patientId, out var m) && now < m.Until && skill <= m.Skill + SkillMargin && (carries is null || !m.Missing.Any(carries));

    /// <summary>O paciente mudou (piorou, desmaiou, trocou de compartimento): vale olhar de novo.</summary>
    public void Forget(int patientId) => marks.Remove(patientId);
}
