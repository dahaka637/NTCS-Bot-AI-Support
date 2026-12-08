namespace NtcsBotAi.Core;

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

    public const float ImmediateThreat = 0.8f;
    private const float UrgentThreat = 0.5f;
    private const int MaxRecentFailures = 2;

    /// <summary>Opção bloqueada só pela janela de nova dose que se abre em até isto: vale esperar por ela.</summary>
    public const double SoonSeconds = 3;

    /// <summary>Esperar só compensa se a melhor opção agora exigir mais que isto até a mão (ir ao armário).</summary>
    public const float MaxDetourSeconds = 3;

    /// <summary>Sangramento com curativo eficaz há menos que isto conta como coberto: os outros vêm antes.</summary>
    public const double CoverSeconds = 15;

    /// <summary>Segundos para pôr o conteúdo exigido no item (ex.: o tanque no Ambu), além de buscá-lo.</summary>
    public const float LoadSeconds = 2;
    private const double RecentFailureWindowSeconds = 60;

    /// <param name="allowWait">Falso depois de esperar demais seguidamente: segue com a melhor opção disponível.</param>
    public static Selection Select(Assessment a, MedicProfile m, IReadOnlyList<ItemOption> items, DoseHistory h, double now, Candidate? current, Catalog catalog,
        bool allowWait = true)
    {
        var rejected = new List<(string Id, string Reason)>();
        var viable = new List<Candidate>();
        var waiting = new List<Candidate>();
        // Foco (ex.: a parada): só disputam quem trata o achado de foco e a hemorragia maciça imediata; o resto espera.
        var focus = a.Findings.Where(f => catalog.Conditions.Any(c => c.Id == f.ConditionId && c.Focus)).Select(f => f.ConditionId).ToHashSet();
        bool Competes(Finding f) => focus.Count == 0 || focus.Contains(f.ConditionId) || f.Tier == Tier.M && f.Threat >= ImmediateThreat;
        // Não-médico socorrendo outro: só achados que ameaçam a vida; o resto fica para o médico.
        foreach (var finding in a.Findings.Where(f => (!m.LifeSavingOnly || f.Threat >= ImmediateThreat) && Competes(f)))
            foreach (var def in catalog.Interventions.Where(i => i.Treats.Contains(finding.ConditionId)))
                Evaluate(def, finding, a, m, items, h, now, viable, waiting, rejected, catalog);

        // Achado do grupo X, ou que só a cirurgia trata, não se trata aqui: vira um aviso de escalonamento (03 §10).
        var escalation = a.Findings.Any(f => f.Tier == Tier.X || SurgeryOnly(f, catalog)) ? "precisa de cirurgia" : null;
        if (viable.Count == 0 && waiting.Count == 0) return new Selection(null, [], rejected, escalation);

        // Sangramento, ou ameaça imediata, recém-tratado cai para a faixa mais baixa por alguns segundos: cada local recebe o primeiro
        // curativo antes de um segundo no mesmo lugar (no jogo, a perna direita sangrava enquanto a esquerda ganhava sutura), e cada
        // ameaça imediata recebe a primeira ação antes de repetir outra (o Ambu, a cada 2 s, adiava o choque da fibrilação).
        var covered = Covered(a, h, now, catalog);
        bool IsCovered(Candidate c) => covered.Contains((c.Finding.ConditionId, c.Finding.Site));
        // Sangramento coberto cai de faixa; a ameaça imediata coberta fica na faixa dela e só vai para o fim da fila (nunca atrás de um
        // achado urgente ou operacional, nem leva o socorrista para longe).
        int EffectiveBand(Candidate c) => c.Finding.Tier == Tier.M && IsCovered(c) ? 0 : Band(c.Finding.Threat);
        var band = viable.Count == 0 ? -1 : viable.Max(EffectiveBand);
        var ranked = viable.Where(c => EffectiveBand(c) == band).OrderBy(c => IsCovered(c) ? 1 : 0).ThenBy(c => c, Ranking).ToList();
        var chosen = ranked.Count == 0 ? null : Hysteresis(ranked, current, band, EffectiveBand);

        // Espera curta: uma opção melhor sai da janela de nova dose em segundos, e a melhor agora exige ir ao armário (ou não
        // há nenhuma). Ficar é melhor que deixar o paciente; ex.: ventilar a parada respiratória a cada 2 s.
        var soon = waiting.OrderByDescending(EffectiveBand).ThenBy(c => c, Ranking).FirstOrDefault();
        if (allowWait && soon is not null && (chosen is null || chosen.Item is { SecondsToHand: > MaxDetourSeconds }
                && (EffectiveBand(soon) > EffectiveBand(chosen) || EffectiveBand(soon) == EffectiveBand(chosen) && soon.Score > chosen.Score * SwitchMargin)))
            return new Selection(null, ranked, rejected, escalation, viable, Waiting: true);
        return new Selection(chosen, ranked, rejected, escalation, viable);
    }

    private static bool SurgeryOnly(Finding f, Catalog catalog) =>
        catalog.Procedures.Any(p => p.Treats.Contains(f.ConditionId)) && !catalog.Interventions.Any(i => i.Treats.Contains(f.ConditionId));

    /// <summary>
    /// Achados de sangramento (grupo M) ou de ameaça imediata com uma intervenção que os trata confirmada no mesmo local há menos de
    /// <see cref="CoverSeconds"/>.
    /// </summary>
    private static HashSet<(string, BodySite)> Covered(Assessment a, DoseHistory h, double now, Catalog catalog)
    {
        var covered = new HashSet<(string, BodySite)>();
        var recent = h.For(a.Snapshot.PatientId).Where(t => t.State == ExecutionState.Triggered && now - t.TriggeredAt < CoverSeconds).ToList();
        if (recent.Count == 0) return covered;
        foreach (var f in a.Findings.Where(f => f.Tier == Tier.M || f.Threat >= ImmediateThreat))
            if (recent.Any(t => t.Site == f.Site && catalog.Find(t.InterventionId)?.Treats.Contains(f.ConditionId) == true))
                covered.Add((f.ConditionId, f.Site));
        return covered;
    }

    private static void Evaluate(InterventionDef def, Finding finding, Assessment a, MedicProfile m, IReadOnlyList<ItemOption> items, DoseHistory h, double now,
        List<Candidate> viable, List<Candidate> waiting, List<(string Id, string Reason)> rejected, Catalog catalog)
    {
        var stageIds = catalog.SurgicalStageIds;
        var site = def.TargetSite(finding);
        var patient = a.Snapshot;
        List<ItemOption?> options = def.ItemIds.Length == 0 ? [null] : [.. items.Where(i => def.ItemIds.Contains(i.ItemId))];
        if (options.Count == 0)
        {
            rejected.Add((def.Id, "sem item"));
            return;
        }

        var p = SkillMath.Success(def.Formula, m.MedicalSkill, def.RequiredSkill, m.VanillaSkillCheck);
        // Local em cirurgia: só o cirurgião mexe nele, pelas etapas do procedimento (desenho da cirurgia §7.3).
        var surgicalSite = stageIds.Any(id => patient.Get(id, site) > 0);
        foreach (var listed in options)
        {
            // Item sem o conteúdo exigido (o Ambu vazio do armário): opção com o conteúdo mais próximo, somando buscar e pôr.
            var content = listed is null ? null : ContentFor(def, listed, items);
            // A carga passa a ser a do conteúdo novo (a bateria avulsa informa a dela; sem informação, null = suficiente).
            var item = content is null ? listed
                : listed! with { Tags = [.. listed.Tags ?? [], content.ItemId], SecondsToHand = listed.SecondsToHand + content.SecondsToHand + LoadSeconds,
                    Charges = content.Charges };
            var reason =
                surgicalSite ? "cirurgia em andamento no local"
                : def.Blocker(new BlockerContext(patient, site, item, m)) is { } blocker ? $"bloqueio: {blocker}"
                : def.MaxPatientCategory is { } max && a.Category > max ? $"paciente pior que {max}"
                : def.NeedsModProcessing && m.Restricted ? "processamento do mod não verificável"
                : h.RecentFailures(patient.PatientId, def.Id, site, now, RecentFailureWindowSeconds) >= MaxRecentFailures ? "falhou 2 vezes em 60 s"
                : (1 - p) * def.FailureHarm > RiskLimit ? "risco de falha alto"
                : null;
            // Bloqueada só pela janela de nova dose que se abre logo, ou por uma ferramenta em recarga (o Ambu e o desfibrilador
            // do NT zeram a condição por ~1 s depois do uso; sem bateria não conta): vira candidata a espera, pontuada como viável.
            var soon = false;
            if (reason is null)
            {
                var locked = h.IsLockedOut(patient.PatientId, def.Id, site, def.RedoseSeconds, now);
                var notReady = item is { Ready: false };
                if (locked || notReady)
                {
                    reason = locked ? "dose recente" : "item não está pronto";
                    soon = (!locked || !h.IsLockedOut(patient.PatientId, def.Id, site, def.RedoseSeconds, now + SoonSeconds))
                        && (!notReady || def.ReusableItem && item!.Charges is not 0);
                }
            }
            float? etr = null;
            if ((reason is null || soon) && def.Etr is not null)
            {
                etr = def.Etr(new EtrContext(finding, patient, m, item, items,
                    id => catalog.Find(id) is { } other && h.IsLockedOut(patient.PatientId, id, other.TargetSite(finding), other.RedoseSeconds, now)));
                if (etr is null)
                {
                    reason = "ETR inviável";
                    soon = false;
                }
            }
            if (reason is not null)
            {
                rejected.Add((def.Id, reason));
                if (!soon) continue;
            }
            var toHand = item?.SecondsToHand ?? 0;
            var score = (etr is { } seconds ? finding.Threat / (1 + seconds) : finding.Threat * def.Benefit * p / (1 + toHand + def.ApplySeconds)) * TierWeight(finding.Tier);
            if (item is { Contaminated: true }) score /= 2;
            (soon ? waiting : viable).Add(new Candidate(def, finding, site, item, score, etr ?? toHand + def.ApplySeconds, content));
        }
    }

    private static ItemOption? ContentFor(InterventionDef def, ItemOption item, IReadOnlyList<ItemOption> items) =>
        def.RequiredContent.TryGetValue(item.ItemId, out var accepted) && !accepted.Any(c => item.Tags?.Contains(c) == true)
            // Só conteúdo que sirva: a bateria zerada (até a de dentro do próprio aparelho) e o tanque no fim não são refil.
            ? items.Where(i => accepted.Contains(i.ItemId) && i.Ready && i.Charges is not 0).OrderBy(i => i.SecondsToHand).ThenBy(i => i.ItemEntityId ?? int.MaxValue)
                .FirstOrDefault()
            : null;

    // Um achado novo numa faixa mais alta preempta o atual sem margem.
    private static Candidate Hysteresis(IReadOnlyList<Candidate> ranked, Candidate? current, int band, Func<Candidate, int> effectiveBand)
    {
        var best = ranked[0];
        if (current is null || effectiveBand(current) != band) return best;
        var still = ranked.FirstOrDefault(c => SameChoice(c, current));
        return still is not null && best.Score <= still.Score * SwitchMargin ? still : best;
    }

    /// <summary>
    /// A escolha feita antes continua viável na seleção nova (mesma intervenção, local e item, passando por todos os filtros contra a
    /// leitura atual): conferido imediatamente antes de aplicar, porque o paciente muda durante a busca.
    /// </summary>
    /// <param name="readyToApply">Na hora de aplicar: preparo pendente (o Ambu que perdeu o tanque) não conta como pronto.</param>
    public static bool StillViable(Selection fresh, Candidate chosen, bool readyToApply = false) =>
        (fresh.Viable ?? fresh.Ranked).Any(c => SameChoice(c, chosen) && (!readyToApply || c.Content is null));

    public static bool SameChoice(Candidate a, Candidate b) =>
        a.Intervention.Id == b.Intervention.Id && a.Site == b.Site && a.Item?.ItemId == b.Item?.ItemId && a.Item?.ItemEntityId == b.Item?.ItemEntityId;

    /// <summary>Faixas de ameaça: 2 = ≥ 0,8; 1 = ≥ 0,5; 0 = o resto.</summary>
    public static int Band(float threat) => threat >= ImmediateThreat ? 2 : threat >= UrgentThreat ? 1 : 0;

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
