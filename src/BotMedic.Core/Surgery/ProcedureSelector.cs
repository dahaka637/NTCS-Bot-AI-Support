namespace BotMedic.Core;

/// <summary>
/// O que a seleção de um procedimento precisa saber do jogo: se este bot pode operar (desenho §7.2), se a rotina de cirurgia
/// do mod está disponível, o material, o estado do paciente para a anestesia (§7.4) e o que falhou há pouco nele.
/// </summary>
public readonly record struct SurgeryContext(bool SurgeonAllowed, bool PortAvailable, bool HasKit, Func<string, bool> HasItem,
    bool Unconscious, bool AnesthesiaSafe, bool PropofolAvailable, bool AnalgesiaPossible, bool PatientIsPlayer,
    Func<string, bool>? RecentlyFailed = null);

/// <summary>O procedimento escolhido, onde, e o preparo de anestesia que ele exige.</summary>
public sealed record ProcedureChoice(ProcedureDef Procedure, Finding Finding, BodySite Site, bool NeedsPropofol, bool NeedsAnalgesia);

public sealed record ProcedureSelection(ProcedureChoice? Chosen, IReadOnlyList<(string Id, string Reason)> Rejected);

/// <summary>Escolhe a cirurgia de um paciente e decide se é hora de operar (desenho da cirurgia §7.1 e §7.4).</summary>
public static class ProcedureSelector
{
    /// <summary>Choque previsto máximo para operar um paciente acordado só com analgesia (pesquisa/02: &gt; 30 já para a respiração).</summary>
    public const float AwakeShockLimit = 25;

    public static ProcedureSelection Select(Assessment a, MedicProfile surgeon, SurgeryContext ctx, Catalog catalog)
    {
        var rejected = new List<(string Id, string Reason)>();
        foreach (var finding in a.Findings.OrderByDescending(f => f.Threat))
            foreach (var procedure in catalog.Procedures.Where(p => p.Treats.Contains(finding.ConditionId)))
            {
                var site = procedure.Site(finding);
                if (!procedure.Indicated(a.Snapshot, site) && !procedure.Open(a.Snapshot, site)) continue;
                var reason =
                    !ctx.SurgeonAllowed ? "não pode operar"
                    : ctx.RecentlyFailed?.Invoke(procedure.Id) == true ? "falhou há pouco"
                    : !ctx.PortAvailable ? "cirurgia indisponível"
                    : !ctx.HasKit ? "sem kit cirúrgico"
                    : MissingItem(procedure, ctx.HasItem) is { } item ? $"sem {item}"
                    : procedure.Steps.Any(s => Risky(s, surgeon)) ? "risco de falha alto"
                    : ctx.PatientIsPlayer && !ctx.Unconscious ? "jogador acordado"
                    : null;
                if (reason is not null)
                {
                    rejected.Add((procedure.Id, reason));
                    continue;
                }
                // Acordado, a pele afastada e o osso aberto geram choque traumático; anestesia profunda ou inconsciência o anulam.
                // O curto vai com analgesia: o propofol é raro e fica para o longo (AnesthesiaPlan decide igual).
                if (ctx.Unconscious || ctx.AnesthesiaSafe) return new ProcedureSelection(new ProcedureChoice(procedure, finding, site, false, false), rejected);
                if (procedure.ShockLoad < AwakeShockLimit && ctx.AnalgesiaPossible)
                    return new ProcedureSelection(new ProcedureChoice(procedure, finding, site, false, true), rejected);
                if (ctx.PropofolAvailable) return new ProcedureSelection(new ProcedureChoice(procedure, finding, site, true, false), rejected);
                rejected.Add((procedure.Id, "precisa de propofol"));
            }
        return new ProcedureSelection(null, rejected);
    }

    /// <summary>
    /// Opera agora? Nunca com primeiros socorros prestes a agir (espera curta). O que salva a vida, se os primeiros socorros
    /// não têm achado de ameaça igual ou maior (no empate vão antes: o torniquete leva segundos, a cirurgia não); o
    /// restaurador, só com o paciente estável (sem achado imediato) e sem primeiros socorros na mesma faixa ou acima.
    /// </summary>
    public static bool ShouldOperateNow(Assessment a, Selection firstAid, ProcedureChoice choice)
    {
        if (firstAid.Waiting) return false;
        if (choice.Procedure.LifeSaving) return firstAid.Chosen is not { } urgent || urgent.Finding.Threat < choice.Finding.Threat;
        var firstAidBand = firstAid.Chosen is { } chosen ? TreatmentSelector.Band(chosen.Finding.Threat) : -1;
        return a.Category != TriageCategory.Immediate && firstAidBand < TreatmentSelector.Band(choice.Finding.Threat);
    }

    private static string? MissingItem(ProcedureDef procedure, Func<string, bool> hasItem) =>
        procedure.Steps.Where(s => s.Action == StepAction.Item && !s.Tools.Any(hasItem)).Select(s => s.Tools[0]).FirstOrDefault();

    // O mesmo filtro de risco das intervenções, com a fórmula do mod (habilidade sobre o requisito).
    private static bool Risky(ProcedureStep step, MedicProfile surgeon) =>
        (1 - SkillMath.Success(SkillFormula.Linear, surgeon.MedicalSkill, step.RequiredSkill, surgeon.VanillaSkillCheck)) * step.FailureHarm > TreatmentSelector.RiskLimit;
}
