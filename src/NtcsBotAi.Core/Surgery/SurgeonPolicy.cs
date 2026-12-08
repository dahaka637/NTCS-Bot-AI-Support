namespace NtcsBotAi.Core;

/// <summary>Um bot da equipe como a política de cirurgião o vê. Disponível = vivo e consciente.</summary>
public readonly record struct SurgeonCandidate(int Id, bool IsMedicByJob, float MedicalSkill, bool Available);

/// <summary>
/// Quem pode começar uma cirurgia (desenho §7.2, regras do usuário): ninguém, com um jogador médico capaz na equipe; o
/// médico de profissão; o não-médico (inclusive o substituto e quem tem ordem) só sem médico disponível e com medicina alta,
/// ou com mais medicina que o melhor médico disponível.
/// </summary>
public static class SurgeonPolicy
{
    /// <summary>Medicina mínima de um não-médico para operar sem médico disponível.</summary>
    public const float NonMedicMinSkill = 60;

    public static bool CanOperate(SurgeonCandidate who, IReadOnlyList<SurgeonCandidate> crewBots, bool ablePlayerMedic)
    {
        if (ablePlayerMedic || !who.Available) return false;
        if (who.IsMedicByJob) return true;
        var medics = crewBots.Where(c => c.IsMedicByJob && c.Available).ToList();
        return medics.Count == 0 ? who.MedicalSkill >= NonMedicMinSkill : who.MedicalSkill > medics.Max(m => m.MedicalSkill);
    }
}
