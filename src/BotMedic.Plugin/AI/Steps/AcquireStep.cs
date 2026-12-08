using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Escolhe o tratamento e põe o item com o médico. Item no mundo: reserva, caminha até ele e, imediatamente antes de pegar,
/// confere de novo que é seguro (FR-04): o GetItem do jogo pegaria sem essa checagem.
/// </summary>
internal sealed class AcquireStep : IStepHandler
{
    private const float ItemReach = 50;

    /// <summary>Durante a espera curta por uma nova dose, de quanto em quanto tempo selecionar de novo.</summary>
    private const double WaitRecheckSeconds = 0.5;

    /// <summary>Teto de uma espera curta seguida: passado isto, segue com a melhor opção disponível (nunca fica parado à toa).</summary>
    private const double MaxWaitSeconds = 5;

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
        if (SecureStep.Needed(ctx.Medic, ctx.Patient) && (!session.Secured || ctx.Now >= session.SecureRetryAt) || SecureStep.SuitNeedsAir(ctx))
            return StepResult.Advance(SessionStep.Secure, "assegurar o paciente");
        if (session.Current is null && Choose(ctx) is { } noChoice) return noChoice;
        var chosen = session.Current!;
        if (chosen.Item?.ItemEntityId is not { } itemId) return StepResult.Advance(SessionStep.Position, $"{chosen.Intervention.Id} não usa item");
        if (ItemFinder.Resolve(itemId) is not { } item || item.Removed) return Reselect(ctx, "o item sumiu", null);
        if (ItemFinder.IsWithMedic(ctx.Medic, item)) return StepResult.Advance(SessionStep.Position, $"com {item.Name}");

        var round = ctx.Round;
        if (!round.Reservations.TryReserve(item.ID, session.Key, ctx.Now) || !ItemFinder.IsSafeToTake(ctx.Medic, item, round, session.Key, ctx.Now, requireReach: false))
            return Reselect(ctx, "item reservado por outro ou inseguro", null);
        round.Ownership.ReportProgress(session.Key, $"acquire:{item.ID}", ctx.Now);
        var walk = ctx.RunChild($"goto-item:{item.ID}", () =>
            new AIObjectiveGoTo(item, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier) { CloseEnough = ItemReach });
        if (walk == ChildState.Running) return StepResult.Running();
        if (walk == ChildState.Failed) return Reselect(ctx, "item inalcançável", item);

        // O item pode ter mudado de dono durante a caminhada: confere de novo, já ao alcance, antes de pegar.
        var shelf = item.ParentInventory;
        if (!ItemFinder.IsSafeToTake(ctx.Medic, item, round, session.Key, ctx.Now, requireReach: true) || !ItemFinder.TakeItem(ctx.Medic, item))
            return Reselect(ctx, "não deu para pegar o item com segurança", item);
        round.Ownership.ReportProgress(session.Key, $"pickup:{item.ID}", ctx.Now);
        TakeExtras(ctx, item, shelf);
        return StepResult.Advance(SessionStep.Position, $"pegou {item.Name}");
    }

    public void Exit(StepContext ctx) => ctx.CancelChildren();

    /// <summary>Seleção para o paciente com os itens que o médico alcança; guarda a última para o <c>botmedic patient</c>.</summary>
    internal static Selection Select(StepContext ctx)
    {
        var assessment = ctx.Round.AssessmentOf(ctx.Patient.ID)!;
        var items = ItemFinder.Options(ctx.Medic, ctx.Round.ItemIds, ctx.Round, ctx.Session.Key, ctx.Now);
        var allowWait = !ctx.Session.Waiting || ctx.Now - ctx.Session.WaitingSince < MaxWaitSeconds;
        var selection = TreatmentSelector.Select(assessment, DutyReader.MedicProfileOf(ctx.Medic, ctx.Patient, ctx.Manager), items, ctx.Round.Doses, ctx.Now, null,
            ctx.Round.ActiveCatalog, allowWait);
        ctx.Round.LastSelection[ctx.Patient.ID] = selection;
        if (selection.Escalation is { } escalation
            && (!ctx.Round.LastEscalation.TryGetValue(ctx.Patient.ID, out var last) || ctx.Now - last >= EscalationCooldownSeconds))
        {
            ctx.Round.LastEscalation[ctx.Patient.ID] = ctx.Now;
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"escalonar: {escalation}");
            Speech.Escalation(ctx.Medic, ctx.Patient);
        }
        return selection;
    }

    /// <summary>Seleciona o tratamento; devolve um resultado só quando não há o que escolher ainda.</summary>
    private static StepResult? Choose(StepContext ctx)
    {
        if (ctx.Round.AssessmentOf(ctx.Patient.ID) is null) return StepResult.Running(); // aguarda a primeira leitura
        var session = ctx.Session;
        if (ctx.Now < session.NextSelectAt) return StepResult.Running();
        var selection = Select(ctx);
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
                ctx.Round.Unactionable.Mark(ctx.Patient.ID, profile.MedicalSkill, ctx.Now);
            // Só pede item para ameaça imediata ou urgente: para casos leves a fala viraria ruído.
            if (ctx.Round.AssessmentOf(ctx.Patient.ID)?.Category is TriageCategory.Immediate or TriageCategory.Urgent
                && selection.Rejected.FirstOrDefault(r => r.Reason == "sem item").Id is { } missing
                && ctx.Round.ActiveCatalog.Interventions.FirstOrDefault(i => i.Id == missing)?.ItemIds.FirstOrDefault() is { } itemId)
                Speech.MissingItem(ctx.Medic, itemId);
            return StepResult.Advance(SessionStep.Release, $"nada acionável ({why})");
        }
        ctx.Session.Current = chosen;
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"escolha: {chosen.Intervention.Id} em {chosen.Site} com {chosen.Item?.ItemId ?? "nada"} ({chosen.Item?.Source})");
        return null;
    }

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
