namespace NtcsBotAi.Core;

/// <summary>O que um bloqueio pode ver para recusar uma intervenção.</summary>
public readonly record struct BlockerContext(PatientSnapshot Patient, BodySite Site, ItemOption? Item, MedicProfile Medic);

/// <summary>
/// O que o cálculo de tempo esperado até a reversão pode ver (o <c>Finding</c> diz se é parada ou fibrilação). <c>LockedOut</c> diz se
/// uma intervenção (por id) está na janela de nova dose: uma alternativa só conta se der para usá-la agora.
/// </summary>
public readonly record struct EtrContext(Finding Finding, PatientSnapshot Patient, MedicProfile Medic, ItemOption? Item, IReadOnlyList<ItemOption> AllItems,
    Func<string, bool>? LockedOut = null);

/// <summary>Uma intervenção de um perfil, com os valores normativos de 03 §8.</summary>
public sealed record InterventionDef
{
    public required string Id { get; init; }
    public required string[] Treats { get; init; }

    /// <summary>Itens em ordem de preferência; vazio = sem item.</summary>
    public required string[] ItemIds { get; init; }

    public required SkillFormula Formula { get; init; }
    public required float RequiredSkill { get; init; }
    public required float Benefit { get; init; }
    public required float FailureHarm { get; init; }
    public required float ApplySeconds { get; init; }
    public float DeliverySeconds { get; init; }
    public float RedoseSeconds { get; init; }

    /// <summary>O benefício depende do processamento fisiológico do mod: desativada no modo restrito.</summary>
    public bool NeedsModProcessing { get; init; }

    /// <summary>Recusa a intervenção quando o paciente está pior que este limite (<c>null</c> = sem limite).</summary>
    public TriageCategory? MaxPatientCategory { get; init; }

    public required string[] RequiredAfflictionIds { get; init; }
    public Func<Finding, BodySite> TargetSite { get; init; } = finding => finding.Site;

    /// <summary>
    /// Item → conteúdos aceitos dentro dele, qualquer um serve (tanque no Ambu, bateria no AED); vazio quando não há. Conteúdo gasto
    /// conta como ausente, e o item vazio pode ser preparado com um conteúdo à mão (03 §4).
    /// </summary>
    public IReadOnlyDictionary<string, string[]> RequiredContent { get; init; } = new Dictionary<string, string[]>();

    /// <summary>A execução depende do handler do mod médico: desativada quando o mod está "sem resposta".</summary>
    public bool UsesProfileHandler { get; init; }

    /// <summary>O item não se gasta no uso (ferramenta: chave, desfibrilador, Ambu): uma unidade basta para várias aplicações.</summary>
    public bool ReusableItem { get; init; }

    /// <summary>Motivo para recusar, ou <c>null</c>.</summary>
    public Func<BlockerContext, string?> Blocker { get; init; } = _ => null;

    /// <summary>Tempo esperado até a reversão (ressuscitação); <c>null</c> = inviável. Ausente nas demais intervenções.</summary>
    public Func<EtrContext, float?>? Etr { get; init; }

    public required Func<EvidenceInput, ExecutionSignal> Evidence { get; init; }
}
