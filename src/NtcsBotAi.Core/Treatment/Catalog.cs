namespace NtcsBotAi.Core;

public sealed record ValidationReport(IReadOnlyList<string> DisabledConditions, IReadOnlyList<string> DisabledInterventions, IReadOnlyList<string> Messages);

/// <summary>Condições e intervenções de todos os pacotes de um perfil, validadas contra o conteúdo instalado.</summary>
public sealed class Catalog
{
    private Catalog(IReadOnlyList<ConditionDef> conditions, IReadOnlyList<InterventionDef> interventions, IReadOnlyList<ProcedureDef> procedures,
        IReadOnlyList<string> surgicalStageIds)
    {
        Conditions = conditions;
        Interventions = interventions;
        Procedures = procedures;
        SurgicalStageIds = surgicalStageIds;
    }

    public IReadOnlyList<ConditionDef> Conditions { get; }
    public IReadOnlyList<InterventionDef> Interventions { get; }
    public IReadOnlyList<ProcedureDef> Procedures { get; }
    public IReadOnlyList<string> SurgicalStageIds { get; }

    /// <summary>Junta os pacotes; falha se um id de condição ou intervenção aparecer duas vezes.</summary>
    public static Catalog From(IEnumerable<IProtocolPack> packs)
    {
        var list = packs.ToList();
        var conditions = list.SelectMany(p => p.Conditions).ToList();
        var interventions = list.SelectMany(p => p.Interventions).ToList();
        var procedures = list.SelectMany(p => p.Procedures).ToList();
        var duplicated = conditions.Select(c => c.Id).Concat(interventions.Select(i => i.Id)).Concat(procedures.Select(p => p.Id))
            .GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicated.Count > 0) throw new InvalidOperationException($"IDs duplicados entre pacotes: {string.Join(", ", duplicated)}");
        return new Catalog(conditions, interventions, procedures, list.SelectMany(p => p.SurgicalStageIds).Distinct().ToList());
    }

    public InterventionDef? Find(string interventionId) => Interventions.FirstOrDefault(i => i.Id == interventionId);

    public ProcedureDef? FindProcedure(string procedureId) => Procedures.FirstOrDefault(p => p.Id == procedureId);

    /// <summary>Cópia sem as intervenções escolhidas (ex.: as que dependem do handler de um mod que parou de responder).</summary>
    public Catalog WithoutInterventions(Func<InterventionDef, bool> remove) =>
        new(Conditions, Interventions.Where(i => !remove(i)).ToList(), Procedures, SurgicalStageIds);

    /// <summary>
    /// Desativa o que depende de conteúdo ausente: condição ou intervenção com affliction exigida que falta, e intervenção
    /// sem nenhum item restante. Um item sai se ele, ou o conteúdo que ele exige, não existir; os demais ficam.
    /// </summary>
    public Catalog Validate(Func<string, bool> afflictionExists, Func<string, bool> itemExists, out ValidationReport report)
    {
        var disabledConditions = new List<string>();
        var disabledInterventions = new List<string>();
        var messages = new List<string>();

        var conditions = new List<ConditionDef>();
        foreach (var condition in Conditions)
        {
            var missing = condition.RequiredAfflictionIds.Where(a => !afflictionExists(a)).ToList();
            if (missing.Count == 0)
            {
                conditions.Add(condition);
                continue;
            }
            disabledConditions.Add(condition.Id);
            messages.Add($"condição {condition.Id} desativada: affliction ausente ({string.Join(", ", missing)})");
        }

        var interventions = new List<InterventionDef>();
        foreach (var intervention in Interventions)
        {
            var missing = intervention.RequiredAfflictionIds.Where(a => !afflictionExists(a)).ToList();
            if (missing.Count > 0)
            {
                disabledInterventions.Add(intervention.Id);
                messages.Add($"intervenção {intervention.Id} desativada: affliction ausente ({string.Join(", ", missing)})");
                continue;
            }
            var kept = intervention.ItemIds.Where(item => itemExists(item)
                && (!intervention.RequiredContent.TryGetValue(item, out var contents) || contents.Any(itemExists))).ToArray();
            foreach (var removed in intervention.ItemIds.Except(kept)) messages.Add($"intervenção {intervention.Id}: item {removed} (ou o conteúdo dele) ausente");
            if (intervention.ItemIds.Length > 0 && kept.Length == 0)
            {
                disabledInterventions.Add(intervention.Id);
                messages.Add($"intervenção {intervention.Id} desativada: nenhum item restante");
                continue;
            }
            interventions.Add(kept.Length == intervention.ItemIds.Length ? intervention : intervention with { ItemIds = kept });
        }

        // Procedimento: afecção exigida e ao menos um item por etapa (ferramenta do kit ou consumível) presentes no conteúdo.
        var procedures = new List<ProcedureDef>();
        foreach (var procedure in Procedures)
        {
            var missing = procedure.RequiredAfflictionIds.Where(a => !afflictionExists(a))
                .Concat(procedure.Steps.Where(s => !s.Tools.Any(itemExists)).Select(s => string.Join("/", s.Tools))).ToList();
            if (missing.Count == 0)
            {
                procedures.Add(procedure);
                continue;
            }
            disabledInterventions.Add(procedure.Id);
            messages.Add($"procedimento {procedure.Id} desativado: ausente no conteúdo ({string.Join(", ", missing)})");
        }
        report = new ValidationReport(disabledConditions, disabledInterventions, messages);
        return new Catalog(conditions, interventions, procedures, SurgicalStageIds);
    }
}
