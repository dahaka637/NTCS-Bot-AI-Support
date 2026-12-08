namespace BotMedic.Core;

/// <summary>
/// Escolhe o próximo tratamento (03 §4): filtros rígidos, faixa de ameaça mais alta com candidato viável,
/// pontuação dentro da faixa, histerese e desempate determinístico.
/// </summary>
public static class TreatmentSelector
{
    /// <summary>O candidato atual só é trocado por outro com pontuação acima disto vezes a dele.</summary>
    public const float SwitchMargin = 1.25f;

    /// <summary>Risco máximo aceito: (1 − P) × dano da falha.</summary>
    public const float RiskLimit = 0.05f;

    private const float ImmediateThreat = 0.8f;
    private const float UrgentThreat = 0.5f;
    private const int MaxRecentFailures = 2;
    private const double RecentFailureWindowSeconds = 60;

    public static Selection Select(Assessment a, MedicProfile m, IReadOnlyList<ItemOption> items, DoseHistory h, double now, Candidate? current, Catalog catalog)
    {
        var rejected = new List<(string Id, string Reason)>();
        var viable = new List<Candidate>();
        foreach (var finding in a.Findings)
            foreach (var def in catalog.Interventions.Where(i => i.Treats.Contains(finding.ConditionId)))
                Evaluate(def, finding, a, m, items, h, now, viable, rejected);

        // Achado do grupo X não se trata aqui: vira um aviso de escalonamento (03 §10).
        var escalation = a.Findings.Any(f => f.Tier == Tier.X) ? "precisa de cirurgia" : null;
        if (viable.Count == 0) return new Selection(null, [], rejected, escalation);
        var band = viable.Max(c => Band(c.Finding.Threat));
        var ranked = viable.Where(c => Band(c.Finding.Threat) == band).OrderBy(c => c, Ranking).ToList();
        return new Selection(Hysteresis(ranked, current, band), ranked, rejected, escalation);
    }

    private static void Evaluate(InterventionDef def, Finding finding, Assessment a, MedicProfile m, IReadOnlyList<ItemOption> items, DoseHistory h, double now,
        List<Candidate> viable, List<(string Id, string Reason)> rejected)
    {
        var site = def.TargetSite(finding);
        var patient = a.Snapshot;
        List<ItemOption?> options = def.ItemIds.Length == 0 ? [null] : [.. items.Where(i => def.ItemIds.Contains(i.ItemId))];
        if (options.Count == 0)
        {
            rejected.Add((def.Id, "sem item"));
            return;
        }

        var p = SkillMath.Success(def.Formula, m.MedicalSkill, def.RequiredSkill, m.VanillaSkillCheck);
        foreach (var item in options)
        {
            var reason =
                def.Blocker(new BlockerContext(patient, site, item, m)) is { } blocker ? $"bloqueio: {blocker}"
                : def.MaxPatientCategory is { } max && a.Category > max ? $"paciente pior que {max}"
                : def.NeedsModProcessing && m.Restricted ? "processamento do mod não verificável"
                : h.IsLockedOut(patient.PatientId, def.Id, site, def.RedoseSeconds, now) ? "dose recente"
                : h.RecentFailures(patient.PatientId, def.Id, site, now, RecentFailureWindowSeconds) >= MaxRecentFailures ? "falhou 2 vezes em 60 s"
                : (1 - p) * def.FailureHarm > RiskLimit ? "risco de falha alto"
                : item is { Ready: false } ? "item não está pronto"
                : null;
            float? etr = null;
            if (reason is null && def.Etr is not null)
            {
                etr = def.Etr(new EtrContext(finding, patient, m, item, items));
                if (etr is null) reason = "ETR inviável";
            }
            if (reason is not null)
            {
                rejected.Add((def.Id, reason));
                continue;
            }
            var toHand = item?.SecondsToHand ?? 0;
            var score = (etr is { } seconds ? finding.Threat / (1 + seconds) : finding.Threat * def.Benefit * p / (1 + toHand + def.ApplySeconds)) * TierWeight(finding.Tier);
            if (item is { Contaminated: true }) score /= 2;
            viable.Add(new Candidate(def, finding, site, item, score, etr ?? toHand + def.ApplySeconds));
        }
    }

    // Um achado novo numa faixa mais alta preempta o atual sem margem.
    private static Candidate Hysteresis(IReadOnlyList<Candidate> ranked, Candidate? current, int band)
    {
        var best = ranked[0];
        if (current is null || Band(current.Finding.Threat) != band) return best;
        var still = ranked.FirstOrDefault(c => SameChoice(c, current));
        return still is not null && best.Score <= still.Score * SwitchMargin ? still : best;
    }

    private static bool SameChoice(Candidate a, Candidate b) =>
        a.Intervention.Id == b.Intervention.Id && a.Site == b.Site && a.Item?.ItemId == b.Item?.ItemId && a.Item?.ItemEntityId == b.Item?.ItemEntityId;

    /// <summary>Faixas de ameaça: 2 = ≥ 0,8; 1 = ≥ 0,5; 0 = o resto.</summary>
    private static int Band(float threat) => threat >= ImmediateThreat ? 2 : threat >= UrgentThreat ? 1 : 0;

    private static float TierWeight(Tier tier) => tier switch
    {
        Tier.M => 1.6f,
        Tier.A => 1.5f,
        Tier.R => 1.4f,
        Tier.C => 1.3f,
        Tier.D => 1.1f,
        Tier.O => 1.0f,
        Tier.K => 0.6f,
        _ => 0,
    };

    // Maior pontuação; no empate, item limpo, depois mais perto, depois menor id de entidade.
    private static readonly Comparer<Candidate> Ranking = Comparer<Candidate>.Create((x, y) =>
    {
        var byScore = y.Score.CompareTo(x.Score);
        if (byScore != 0) return byScore;
        var byClean = (x.Item?.Contaminated ?? false).CompareTo(y.Item?.Contaminated ?? false);
        if (byClean != 0) return byClean;
        var byDistance = (x.Item?.SecondsToHand ?? 0).CompareTo(y.Item?.SecondsToHand ?? 0);
        return byDistance != 0 ? byDistance : (x.Item?.ItemEntityId ?? int.MaxValue).CompareTo(y.Item?.ItemEntityId ?? int.MaxValue);
    });
}
