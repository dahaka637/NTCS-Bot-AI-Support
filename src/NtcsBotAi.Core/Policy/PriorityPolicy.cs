namespace NtcsBotAi.Core;

/// <summary>Tudo o que decide a prioridade de um objetivo de atendimento.</summary>
/// <remarks><c>PatientOpen</c>: o paciente está com incisão aberta por esta sessão de cirurgia.</remarks>
public readonly record struct PriorityInput(Mandate Mandate, TriageCategory Category, bool IsSelf, bool HasExecutableWork,
    bool IsOrder, float OrderPriority, bool RescuerIsMedic, bool YieldToOrderInstance, bool OutsideUnprotected, bool PatientOpen = false);

/// <summary>Política única de prioridade, usada pela instância autônoma e pela de ordem (02 §6.4).</summary>
public static class PriorityPolicy
{
    /// <summary>Autocuidado com ameaça à vida.</summary>
    public const float Self = 90;

    /// <summary>Outro paciente com ameaça à vida, socorrista médico ou com ordem: acima do FindSafety (80).</summary>
    public const float OtherLifeMedic = 85;

    /// <summary>Outro paciente com ameaça à vida, socorrista não-médico.</summary>
    public const float OtherLifeNonMedic = 75;

    public const float Urgent = 65;
    public const float Operational = 45;

    /// <summary>Paciente aberto pela sessão de cirurgia: acima das ordens (60 a 70), abaixo do perigo real (100).</summary>
    public const float OpenSurgery = 80;

    /// <summary>Manutenção: só com mandato <see cref="Mandate.Full"/>.</summary>
    public const float Maintenance = 20;

    public static float For(PriorityInput i)
    {
        if (!i.HasExecutableWork || i.YieldToOrderInstance || i.OutsideUnprotected || i.Mandate == Mandate.None) return 0;
        var computed = i.IsSelf ? SelfCare(i.Category) : OtherPatient(i);
        if (i.PatientOpen) computed = Math.Max(computed, OpenSurgery);
        return i.IsOrder ? Math.Max(computed, i.OrderPriority) : computed;
    }

    private static float SelfCare(TriageCategory category) => category switch
    {
        TriageCategory.Immediate => Self,
        TriageCategory.Urgent => Urgent,
        TriageCategory.Delayed => Operational,
        _ => 0,
    };

    private static float OtherPatient(PriorityInput i)
    {
        if (i.Mandate == Mandate.SelfOnly) return 0;
        var medicOrOrder = i.RescuerIsMedic || i.IsOrder;
        return i.Category switch
        {
            TriageCategory.Immediate => medicOrOrder ? OtherLifeMedic : OtherLifeNonMedic,
            _ when i.Mandate == Mandate.LifeSavingOnly => 0,
            TriageCategory.Urgent => Urgent,
            TriageCategory.Delayed => Operational,
            TriageCategory.Minor when i.Mandate == Mandate.Full => Maintenance,
            _ => 0,
        };
    }
}
