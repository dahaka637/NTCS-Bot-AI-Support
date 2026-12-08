namespace NtcsBotAi.Core;

/// <summary>Um bot da equipe como a escolha do médico substituto o vê.</summary>
public readonly record struct CrewMember(int Id, bool IsMedic, bool Available, float MedicalSkill);

/// <summary>
/// Médico substituto (02 §6.5): sem médico disponível na equipe, o bot com mais medicina passa a agir como médico.
/// Com histerese, para o posto não trocar a cada ponto de skill.
/// </summary>
public static class ActingMedic
{
    /// <summary>O substituto atual só perde o posto para quem tiver mais que isto de skill médica a mais.</summary>
    public const float SkillMargin = 10;

    public static int? Choose(IReadOnlyList<CrewMember> crew, int? current)
    {
        if (crew.Any(c => c.IsMedic && c.Available)) return null;
        var candidates = crew.Where(c => c.Available).ToList();
        if (candidates.Count == 0) return null;
        var best = candidates.OrderByDescending(c => c.MedicalSkill).ThenBy(c => c.Id).First();
        var kept = candidates.Where(c => c.Id == current).Select(c => (CrewMember?)c).FirstOrDefault();
        return kept is { } k && k.MedicalSkill + SkillMargin >= best.MedicalSkill ? k.Id : best.Id;
    }
}
