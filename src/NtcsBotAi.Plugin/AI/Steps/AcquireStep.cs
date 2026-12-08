using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// Escolhe o tratamento e põe o item com o médico. Item no mundo: reserva, caminha até ele e, imediatamente antes de pegar,
/// confere de novo que é seguro (FR-04): o GetItem do jogo pegaria sem essa checagem.
/// </summary>
internal sealed class AcquireStep : IStepHandler
{
    /// <summary>Durante a espera curta por uma nova dose, de quanto em quanto tempo selecionar de novo.</summary>
    private const double WaitRecheckSeconds = 0.5;

    /// <summary>Teto de uma espera curta seguida: passado isto, segue com a melhor opção disponível (nunca fica parado à toa).</summary>
    private const double MaxWaitSeconds = 5;

    /// <summary>Durante a busca de um item, de quanto em quanto tempo reavaliar (o paciente pode piorar no caminho).</summary>
    private const double RecheckSeconds = 1;

    /// <summary>No máximo quantos itens a mais levar do mesmo armário numa viagem.</summary>
    private const int MaxExtraItems = 4;

    /// <summary>O aviso de escalonamento sai no máximo uma vez a cada 120 s por paciente.</summary>
    private const double EscalationCooldownSeconds = 120;

    public SessionStep Step => SessionStep.Acquire;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx)
    {
        var session = ctx.Session;
        // Checado a cada ciclo, não só na chegada: o paciente pode desmaiar ou o compartimento piorar durante o atendimento.
        // O local é conferido de novo a cada 15 s (a água pode subir); o traje, sempre que o tanque acabar (ex.: numa RCP longa).
        if (SecureStep.Due(ctx)) return StepResult.Advance(SessionStep.Secure, "assegurar o paciente");
        if (session.Current is null && Choose(ctx) is { } noChoice) return noChoice;
        var chosen = session.Current!;
        if (chosen.Item?.ItemEntityId is not { } itemId) return StepResult.Advance(SessionStep.Position, $"{chosen.Intervention.Id} não usa item");
        if (ItemFinder.Resolve(itemId) is not { } item || item.Removed) return Reselect(ctx, "o item sumiu", null);
        if (ItemFinder.IsWithMedic(ctx.Medic, item))
            return chosen.Content is { ItemEntityId: { } contentId } && !HasUsableContent(item, chosen) ? Recheck(ctx, chosen) ?? Load(ctx, item, chosen, contentId)
                : StepResult.Advance(SessionStep.Position, $"com {item.Name}");
        if (Recheck(ctx, chosen) is { } switched) return switched;

        switch (ItemFetch.Fetch(ctx, item, out var shelf))
        {
            case FetchResult.Walking: return StepResult.Running();
            case FetchResult.Reserved: return Reselect(ctx, "item reservado por outro ou inseguro", null);
            case FetchResult.Unreachable: return Reselect(ctx, "item inalcançável", item);
            case FetchResult.Unsafe: return Reselect(ctx, "não deu para pegar o item com segurança", item);
        }
        TakeExtras(ctx, item, shelf);
        // Com conteúdo a pôr (o Ambu vazio), o próximo ciclo prepara o item antes de ir ao paciente.
        return chosen.Content is not null ? StepResult.Running() : StepResult.Advance(SessionStep.Position, $"pegou {item.Name}");
    }

    public void Exit(StepContext ctx) => ctx.CancelChildren();

    /// <summary>
    /// Seleção para o paciente com os itens que o médico alcança; guarda a última para o <c>ntcsbotai patient</c>. A escolha atual
    /// (ex.: a RCP em andamento) entra na histerese: só é trocada por outra bem melhor ou por ameaça de faixa mais alta.
    /// </summary>
    internal static Selection Select(StepContext ctx)
    {
        var assessment = ctx.Round.AssessmentOf(ctx.Patient.ID)!;
        var items = ItemFinder.Options(ctx.Medic, ctx.Round.ItemIds, ctx.Round, ctx.Session.Key, ctx.Now);
        var allowWait = !ctx.Session.Waiting || ctx.Now - ctx.Session.WaitingSince < MaxWaitSeconds;
        var selection = TreatmentSelector.Select(assessment, DutyReader.MedicProfileOf(ctx.Medic, ctx.Patient, ctx.Manager), items, ctx.Round.Doses, ctx.Now, ctx.Session.Current,
            ctx.Round.ActiveCatalog, allowWait);
        ctx.Round.LastSelection[ctx.Patient.ID] = selection;
        return selection;
    }

    /// <summary>Avisa que o paciente precisa de cirurgia quando este bot não vai operar (no máximo uma vez a cada 120 s).</summary>
    private static void Escalate(StepContext ctx, Selection selection)
    {
        if (selection.Escalation is not { } escalation
            || ctx.Round.LastEscalation.TryGetValue(ctx.Patient.ID, out var last) && ctx.Now - last < EscalationCooldownSeconds) return;
        ctx.Round.LastEscalation[ctx.Patient.ID] = ctx.Now;
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"escalonar: {escalation}");
        Speech.Escalation(ctx.Medic, ctx.Patient);
    }

    /// <summary>
    /// Cirurgia (desenho da cirurgia §7.1): em andamento, volta a ela salvo ameaça imediata nos primeiros socorros; senão, entra
    /// quando há procedimento possível para este bot e é a hora dele.
    /// </summary>
    /// <param name="planned">Este bot tem cirurgia em andamento ou possível (agora ou depois dos primeiros socorros).</param>
    private static StepResult? SurgeryEntry(StepContext ctx, Selection firstAid, out bool planned)
    {
        var session = ctx.Session;
        planned = session.Surgery is not null;
        if (session.Surgery is { } ongoing)
            return firstAid.Chosen is { Finding.Threat: >= TreatmentSelector.ImmediateThreat } ? null
                : StepResult.Advance(SessionStep.Surgery, $"retoma a cirurgia: {ongoing.ProcedureId}");
        var catalog = ctx.Round.ActiveCatalog;
        // A exceção da ordem Aguardar é só para a emergência: cirurgia, não (ADR-0020).
        if (DutyReader.HasWaitOrder(ctx.Patient)) return null;
        if (Runtime.Profile?.Surgery is not { } profile || ctx.Round.AssessmentOf(ctx.Patient.ID) is not { } assessment
            || !assessment.Findings.Any(f => catalog.Procedures.Any(p => p.Treats.Contains(f.ConditionId)))) return null;
        var items = SurgeryReader.Items(ctx);
        var surgeon = DutyReader.MedicProfileOf(ctx.Medic, ctx.Patient, ctx.Manager);
        var context = SurgeryReader.Context(ctx, assessment, items, profile);
        var selection = ProcedureSelector.Select(assessment, surgeon, context, catalog);
        ctx.Round.LastProcedureSelection[ctx.Patient.ID] = selection;
        if (selection.Chosen is not { } choice)
        {
            // Pede o que falta só para quem corre risco: para casos leves a fala viraria ruído.
            if (assessment.Category is TriageCategory.Immediate or TriageCategory.Urgent
                && selection.Rejected.Select(r => Missing(r.Reason, profile)).FirstOrDefault(id => id is not null) is { } missing)
                Speech.SurgeryNeeds(ctx.Medic, ctx.Patient, missing);
            return null;
        }
        planned = true;
        // Aberto e não é hora de seguir (ex.: restaurador com o paciente instável): fecha em vez de deixar aberto esperando.
        if (ProcedureSelector.Now(assessment, firstAid, choice, context) is not { } now) return null;
        choice = now;
        session.Surgery = new SurgeryState(choice.Procedure.Id, choice.Site, choice.NeedsPropofol, choice.NeedsAnalgesia)
        {
            // Quem chegou não pode seguir a cirurgia aberta: só fecha (desenho §7.3).
            Closing = choice.CloseOnly ? "fechamento de emergência" : null,
        };
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia escolhida: {choice.Procedure.Id} em {choice.Site} por {choice.Finding.ConditionId}"
            + (choice.CloseOnly ? ", só fechar" : choice.NeedsPropofol ? ", com propofol" : choice.NeedsAnalgesia ? ", com analgesia" : ""));
        return StepResult.Advance(SessionStep.Surgery, $"operar: {choice.Procedure.Id}");
    }

    /// <summary>Item que faltou numa recusa da escolha de cirurgia (motivos do <see cref="ProcedureSelector"/>).</summary>
    private static string? Missing(string reason, ISurgeryProfile profile) =>
        reason == "sem kit cirúrgico" ? profile.KitItemId
        : reason == "precisa de propofol" ? profile.AnestheticItemId
        : reason.StartsWith("sem ", StringComparison.Ordinal) ? reason[4..]
        : null;

    /// <summary>Seleciona o tratamento; devolve um resultado só quando não há o que escolher ainda.</summary>
    private static StepResult? Choose(StepContext ctx)
    {
        if (ctx.Round.AssessmentOf(ctx.Patient.ID) is null) return StepResult.Running(); // aguarda a primeira leitura
        var session = ctx.Session;
        if (ctx.Now < session.NextSelectAt) return StepResult.Running();
        var selection = Select(ctx);
        if (SurgeryEntry(ctx, selection, out var planned) is { } surgery) return surgery;
        if (!planned) Escalate(ctx, selection);
        if (selection.Waiting)
        {
            // Fica com o paciente: a opção melhor (ex.: ventilar de novo) libera em segundos; ir ao armário seria pior.
            if (!session.Waiting)
            {
                ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, "aguardando nova dose em vez de ir ao armário");
                session.WaitingSince = ctx.Now;
            }
            session.Waiting = true;
            session.NextSelectAt = ctx.Now + WaitRecheckSeconds;
            return StepResult.Running();
        }
        session.Waiting = false;
        if (selection.Chosen is not { } chosen)
        {
            var why = selection.Rejected.Count == 0 ? "nenhum achado" : string.Join("; ", selection.Rejected.Select(r => $"{r.Id}: {r.Reason}").Distinct().Take(4));
            ctx.Round.Failures.Remember(FailureMemory.NothingActionable(ctx.Medic.ID, ctx.Patient.ID), ctx.Now, FailureMemory.NothingActionableTtlSeconds);
            // Vale para os outros também, salvo quando a seleção estava restrita ao que ameaça a vida (não-médico em outro).
            if (DutyReader.MedicProfileOf(ctx.Medic, ctx.Patient, ctx.Manager) is { LifeSavingOnly: false } profile)
                ctx.Round.Unactionable.Mark(ctx.Patient.ID, profile.MedicalSkill, ctx.Now, MissingItems(ctx, selection));
            // Só pede item para ameaça imediata ou urgente: para casos leves a fala viraria ruído.
            if (ctx.Round.AssessmentOf(ctx.Patient.ID)?.Category is TriageCategory.Immediate or TriageCategory.Urgent
                && selection.Rejected.FirstOrDefault(r => r.Reason == "sem item").Id is { } missing
                && ctx.Round.ActiveCatalog.Interventions.FirstOrDefault(i => i.Id == missing)?.ItemIds.FirstOrDefault() is { } itemId)
                Speech.MissingItem(ctx.Medic, itemId);
            return StepResult.Advance(SessionStep.Release, $"nada acionável ({why})");
        }
        ctx.Session.Current = chosen;
        session.NextSelectAt = ctx.Now + RecheckSeconds;
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"escolha: {chosen.Intervention.Id} em {chosen.Site} com {chosen.Item?.ItemId ?? "nada"} ({chosen.Item?.Source})");
        return null;
    }

    /// <summary>
    /// Reavaliação durante a busca: ameaça de faixa mais alta, opção bem melhor ou a escolha que deixou de valer
    /// trocam a busca; senão, <c>null</c> e a busca continua.
    /// </summary>
    private static StepResult? Recheck(StepContext ctx, Candidate chosen)
    {
        var session = ctx.Session;
        if (ctx.Now < session.NextSelectAt) return null;
        session.NextSelectAt = ctx.Now + RecheckSeconds;
        var fresh = Select(ctx);
        var reason = !fresh.Waiting && fresh.Chosen is { } other && !TreatmentSelector.SameChoice(other, chosen) ? $"reavaliação: {other.Intervention.Id} antes"
            : !TreatmentSelector.StillViable(fresh, chosen) ? "a escolha deixou de valer" : null;
        if (reason is null)
        {
            // Mesma escolha, conteúdo planejado diferente (o tanque escolhido sumiu ou outro ficou mais perto): segue com o novo.
            if ((fresh.Viable ?? fresh.Ranked).FirstOrDefault(c => TreatmentSelector.SameChoice(c, chosen)) is { } same
                && same.Content?.ItemEntityId != chosen.Content?.ItemEntityId)
            {
                if (chosen.Content?.ItemEntityId is { } oldContent) ctx.Round.Reservations.Release(oldContent, session.Key);
                session.Current = same;
            }
            return null;
        }
        foreach (var id in new[] { chosen.Item?.ItemEntityId, chosen.Content?.ItemEntityId })
            if (id is { } itemId) ctx.Round.Reservations.Release(itemId, session.Key);
        return Reselect(ctx, reason, null);
    }

    /// <summary>O item já tem um conteúdo aceito pela intervenção e ainda utilizável.</summary>
    private static bool HasUsableContent(Item item, Candidate chosen) =>
        chosen.Intervention.RequiredContent.TryGetValue(item.Prefab.Identifier.Value, out var accepted)
        && item.ContainedItems.Any(i => accepted.Contains(i.Prefab.Identifier.Value) && !ItemFinder.Depleted(i));

    /// <summary>
    /// Prepara o item vazio ou gasto (o Ambu do armário, o tanque vazio, a bateria zerada do AED): busca o conteúdo escolhido pela
    /// seleção, tira o que estiver gasto (ou não servir) e põe o novo.
    /// </summary>
    private static StepResult Load(StepContext ctx, Item item, Candidate chosen, int contentId)
    {
        if (ItemFinder.Resolve(contentId) is not { Removed: false } content) return Reselect(ctx, "o conteúdo sumiu", null);
        // Conferido de novo antes de pôr: o tanque pode ter ido para um traje (até o do próprio médico) depois da escolha.
        if (ItemFinder.InBreathingGear(content)) return Reselect(ctx, $"{content.Name} agora protege a respiração de alguém", content);
        if (ItemFinder.Depleted(content)) return Reselect(ctx, $"{content.Name} está gasto", content);
        if (!ItemFinder.IsWithMedic(ctx.Medic, content))
            return ItemFetch.Fetch(ctx, content, out _) switch
            {
                FetchResult.Walking => StepResult.Running(),
                FetchResult.Taken => StepResult.Running(),
                FetchResult.Reserved => Reselect(ctx, "conteúdo reservado por outro ou inseguro", null),
                _ => Reselect(ctx, "conteúdo inalcançável", content),
            };
        // O compartimento costuma ter lugar para um só: o gasto (ou o que não serve a esta intervenção) sai para o médico ou para o chão.
        var accepted = chosen.Intervention.RequiredContent.TryGetValue(item.Prefab.Identifier.Value, out var ids) ? ids : [];
        foreach (var old in item.ContainedItems.Where(i => ItemFinder.Depleted(i) || !accepted.Contains(i.Prefab.Identifier.Value)).ToList())
        {
            if (!ItemFinder.StoreItem(ctx.Medic, old)) old.Drop(ctx.Medic);
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"{old.Name} tirado de {item.Name}");
        }
        if (item.OwnInventory?.TryPutItem(content, ctx.Medic) != true) return Reselect(ctx, $"não coube {content.Name} em {item.Name}", content);
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"{content.Name} posto em {item.Name} ({item.Prefab.Identifier})");
        return StepResult.Running();
    }

    /// <summary>Itens das intervenções recusadas por falta de item: quem carrega um deles não fica excluído pela marca.</summary>
    private static List<string> MissingItems(StepContext ctx, Selection selection) =>
        [.. selection.Rejected.Where(r => r.Reason == "sem item").SelectMany(r => ctx.Round.ActiveCatalog.Find(r.Id)?.ItemIds ?? []).Distinct()];

    /// <summary>
    /// Leva junto, do mesmo armário, o que o paciente ainda precisa (as outras opções viáveis, de qualquer faixa): buscar um
    /// item por viagem custava ~9 s cada, e um ferido com seis sangramentos não espera seis viagens.
    /// </summary>
    private static void TakeExtras(StepContext ctx, Item taken, Inventory? shelf)
    {
        if (shelf?.Owner is not Item || !ctx.Round.LastSelection.TryGetValue(ctx.Patient.ID, out var selection)) return;
        // Quantas aplicações distintas (intervenção, local) cada item cobre, menos o que o médico já carrega (inclusive o que
        // acabou de pegar): sem descontar, ele enchia o bolso de bandagens a cada viagem.
        var need = (selection.Viable ?? selection.Ranked).Where(c => c.Item is { Source: ItemSource.World }).GroupBy(c => c.Item!.ItemId)
            .ToDictionary(g => g.Key, g => g.Any(c => c.Intervention.ReusableItem) ? 1 : g.Select(c => (c.Intervention.Id, c.Site)).Distinct().Count());
        var carried = ctx.Medic.Inventory.AllItems.SelectMany(i => i.ContainedItems.Prepend(i))
            .GroupBy(i => i.Prefab.Identifier.Value).ToDictionary(g => g.Key, g => g.Count());
        var extras = new List<string>();
        foreach (var extra in shelf.AllItems.ToList())
        {
            if (extras.Count >= MaxExtraItems) break;
            var id = extra.Prefab.Identifier.Value;
            var have = carried.GetValueOrDefault(id);
            if (extra == taken || !need.TryGetValue(id, out var uses) || uses - have <= 0) continue;
            if (!ItemFinder.IsSafeToTake(ctx.Medic, extra, ctx.Round, ctx.Session.Key, ctx.Now, requireReach: true) || !ItemFinder.StoreItem(ctx.Medic, extra)) continue;
            carried[id] = have + 1;
            extras.Add(extra.Name);
        }
        if (extras.Count > 0) ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"levou junto: {string.Join(", ", extras)}");
    }

    /// <summary>Larga a escolha; o item problemático sai das opções deste médico por 30 s.</summary>
    private static StepResult Reselect(StepContext ctx, string reason, Item? badItem)
    {
        if (badItem is not null)
        {
            ctx.Round.Failures.Remember(FailureMemory.UnreachableItem(ctx.Medic.ID, badItem.ID), ctx.Now, FailureMemory.TtlSeconds);
            ctx.Round.Reservations.Release(badItem.ID, ctx.Session.Key);
        }
        ctx.Session.Current = null;
        ctx.CancelChildren();
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"nova escolha: {reason}");
        return StepResult.Running();
    }
}
