namespace NtcsBotAi.Core;

/// <summary>
/// Avalia um paciente contra as condições de um perfil (03 §2.5). Recebe as condições, e não o catálogo,
/// para não criar o ciclo Clinical → Treatment.
/// </summary>
public static class Assessor
{
    private const float ImmediateThreat = 0.8f;
    private const float UrgentThreat = 0.5f;

    public static Assessment Assess(PatientSnapshot snapshot, IReadOnlyList<ConditionDef> conditions, double? lastArrestAt,
        Func<PatientSnapshot, Prognosis>? prognose = null, Func<PatientSnapshot, bool>? suspended = null)
    {
        if (!snapshot.Vitals.Alive || suspended?.Invoke(snapshot) == true) return new Assessment(snapshot, [], 0, TriageCategory.None);
        var context = new ClinicalContext(snapshot, lastArrestAt);
        var findings = conditions
            .SelectMany(c => c.Sites.Select(site => new Finding(c.Id, c.Tier, site, c.Threat(context, site))))
            .Where(f => f.Threat > 0)
            .OrderBy(f => f.Tier)
            .ThenByDescending(f => f.Threat)
            .ToList();
        var maxThreat = findings.Count == 0 ? 0 : findings.Max(f => f.Threat);
        return new Assessment(snapshot, findings, maxThreat, Categorize(findings, maxThreat), prognose?.Invoke(snapshot));
    }

    private static TriageCategory Categorize(IReadOnlyList<Finding> findings, float maxThreat) =>
        maxThreat >= ImmediateThreat ? TriageCategory.Immediate
        : maxThreat >= UrgentThreat ? TriageCategory.Urgent
        // Achado de M, A, R ou C abaixo de 0,5 também é Delayed: senão um sangramento leve nunca seria tratado.
        : findings.Any(f => f.Tier is Tier.O or Tier.D or Tier.M or Tier.A or Tier.R or Tier.C) ? TriageCategory.Delayed
        : findings.Any(f => f.Tier is Tier.K or Tier.X) ? TriageCategory.Minor
        : TriageCategory.None;
}
