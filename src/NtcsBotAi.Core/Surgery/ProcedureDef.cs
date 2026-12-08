namespace NtcsBotAi.Core;

/// <summary>Como a etapa age: ferramenta do kit cirúrgico (a rotina dos botões do mod) ou consumível aplicado como item.</summary>
public enum StepAction { KitTool, Item }

/// <summary>
/// Uma etapa de um procedimento (pesquisa/04 §3). <c>Done</c> e <c>Ready</c> leem o paciente: o andamento não fica guardado
/// fora dele, e qualquer cirurgião retoma de onde o outro parou.
/// </summary>
public sealed record ProcedureStep
{
    public required string Id { get; init; }
    public required StepAction Action { get; init; }

    /// <summary>KitTool: o id da ferramenta do kit; Item: ids em ordem de preferência.</summary>
    public required string[] Tools { get; init; }

    public required float RequiredSkill { get; init; }
    public required float FailureHarm { get; init; }

    /// <summary>A etapa já fez efeito no local.</summary>
    public required Func<PatientSnapshot, BodySite, bool> Done { get; init; }

    /// <summary>Pode ser feita agora (inclusive a maturação da etapa anterior).</summary>
    public Func<PatientSnapshot, BodySite, bool> Ready { get; init; } = (_, _) => true;

    /// <summary>Repete até <c>Done</c> (a serra soma um pouco por uso).</summary>
    public bool Repeat { get; init; }

    /// <summary>O mod só deixa a etapa agir com o paciente operável (analgesia ou inconsciência): pede o preparo de anestesia.</summary>
    public bool NeedsAnesthesia { get; init; } = true;

    /// <summary>Etapa repetida: a medida que cada ação aumenta (ex.: o osso serrado), para conferir o efeito.</summary>
    public Func<PatientSnapshot, BodySite, float>? Progress { get; init; }

    /// <summary>Segundos em que esta etapa gera choque traumático num paciente acordado sem anestesia profunda.</summary>
    public float ShockSeconds { get; init; }
}

/// <summary>Uma cirurgia de um perfil: os achados que ela resolve, o local e as etapas (a última fecha).</summary>
public sealed record ProcedureDef
{
    /// <summary>Choque traumático por segundo das etapas abertas, com o paciente acordado (pesquisa/04 §4).</summary>
    public const float ShockPerSecond = 2;

    public required string Id { get; init; }
    public required string[] Treats { get; init; }
    public required Func<Finding, BodySite> Site { get; init; }
    public required IReadOnlyList<ProcedureStep> Steps { get; init; }

    /// <summary>A condição que o procedimento resolve ainda está no local.</summary>
    public required Func<PatientSnapshot, BodySite, bool> Indicated { get; init; }

    /// <summary>Alguma etapa está aberta no local.</summary>
    public required Func<PatientSnapshot, BodySite, bool> Open { get; init; }

    /// <summary>Salva a vida: entra na hora e aceita paciente acordado só com analgesia se for curto.</summary>
    public bool LifeSaving { get; init; }

    /// <summary>Amputação, transplante.</summary>
    public bool Irreversible { get; init; }

    public required string[] RequiredAfflictionIds { get; init; }

    /// <summary>Choque previsto num paciente acordado sem anestesia profunda.</summary>
    public float ShockLoad => Steps.Sum(s => s.ShockSeconds) * ShockPerSecond;
}
