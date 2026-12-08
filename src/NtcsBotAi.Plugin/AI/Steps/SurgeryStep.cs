using Barotrauma;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>
/// Executa a cirurgia escolhida (desenho da cirurgia §7.4): separa o material numa viagem, anestesia, aplica cada etapa pelo
/// estado do paciente (ferramenta do kit pelo porto do NT, consumível pelo <c>ApplyTreatment</c>), confere o efeito, espera a
/// maturação ao lado e sempre termina ou fecha. Paciente intocável no meio: pausa, entrega ou para (<see cref="SurgeryHold"/>).
/// </summary>
internal sealed class SurgeryStep : IStepHandler
{
    /// <summary>O NT aplica na hora; isto cobre a leitura seguinte.</summary>
    private const double EvidenceSeconds = 2;

    /// <summary>Intervalo entre duas ações do cirurgião (o NT exige 0,4 s entre botões).</summary>
    private const double ActionSeconds = 1;

    private const int MaxStepFailures = 2;

    /// <summary>Choque traumático em que a cirurgia fecha e encerra (§7.4; acima de 40 vem a parada cardíaca).</summary>
    private const float ShockLimit = 35;

    private const double FirstAidCheckSeconds = 1;

    /// <summary>Depois de medicar, espera o efeito aparecer antes de medicar de novo.</summary>
    private const double MedicationSeconds = 5;

    /// <summary>Teto da espera pela anestesia: o NT leva ~47 s do propofol ao seguro; além disto, a posse vence normalmente.</summary>
    private const double AnesthesiaWaitSeconds = 90;

    /// <summary>Fala de quem começa já fechando (emergência): "fechar a incisão".</summary>
    private const string CloseSpeechId = "close_incision";

    private enum Supply { Ready, Fetching, Missing }

    public SessionStep Step => SessionStep.Surgery;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx)
    {
        var state = ctx.Session.Surgery;
        if (state is null || ctx.Round.ActiveCatalog.FindProcedure(state.ProcedureId) is not { } procedure || Runtime.Profile?.Surgery is not { } profile)
            return Finish(ctx, "sem cirurgia em andamento");
        var patient = PatientReader.Read(ctx.Patient, ctx.Now);
        var stageIds = ctx.Round.ActiveCatalog.SurgicalStageIds;

        // Quem manda no paciente agora (§7.3). Pausado pelo jogador, o mandato não vence; com o choque crítico ou uma ameaça imediata
        // que os primeiros socorros tratam (ex.: parada), segue.
        var changed = state.PausedStages is { } paused && !paused.SetEquals(SurgeryReader.Stages(patient, stageIds));
        var catalog = ctx.Round.ActiveCatalog;
        var immediate = ctx.Round.AssessmentOf(ctx.Patient.ID)?.Findings
            .Any(f => f.Threat >= TreatmentSelector.ImmediateThreat && catalog.Interventions.Any(i => i.Treats.Contains(f.ConditionId))) == true;
        switch (SurgeryHold.Decide(SurgeryReader.PlayerSelecting(ctx.Patient), changed, DutyReader.HasWaitOrder(ctx.Patient), profile.Shock(patient) > ShockLimit,
                    immediate))
        {
            case HoldAction.Stop: return Leave(ctx, "ordem Aguardar: o jogador assume");
            case HoldAction.HandOver: return Leave(ctx, "o jogador assumiu a cirurgia");
            case HoldAction.Pause:
                state.PausedStages ??= SurgeryReader.Stages(patient, stageIds);
                ctx.Round.Ownership.KeepAlive(ctx.Session.Key, ctx.Now);
                Deselect(ctx);
                return StepResult.Running();
        }
        state.PausedStages = null;
        if (procedure.Open(patient, state.Site)) state.WasOpen = true;
        if (state.Closing is null && profile.Shock(patient) > ShockLimit) StartClosing(ctx, state, "choque traumático alto");
        if (state.Closing is null && ctx.Patient.IsPlayer && !Unconscious(patient)) StartClosing(ctx, state, "o jogador acordou");

        if (state.PendingStep is { } pending)
        {
            var plan = Plan(procedure, state, patient);
            var noEffect = procedure.Steps.FirstOrDefault(s => s.Id == pending) is { } acted
                && !ProcedurePlanner.TookEffect(acted, state.PendingProgress, plan, patient, state.Site);
            if (noEffect && ctx.Now - state.ActedAt < EvidenceSeconds) return StepResult.Running();
            state.PendingStep = null;
            if (noEffect)
            {
                if (Failed(ctx, state, pending, "sem efeito") is { } gaveUp) return gaveUp;
            }
            else
            {
                ctx.Round.Ownership.ReportTriggered(ctx.Session.Key, ctx.Now);
                ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia: {pending} feito");
                if (state.FailedStep == pending) (state.FailedStep, state.Failures) = (null, 0);
            }
        }

        // Fogo, água ou pressão no compartimento: assegura e retoma pelo estado do paciente; a trava continua.
        if (SecureStep.Due(ctx))
        {
            Deselect(ctx);
            return StepResult.Advance(SessionStep.Acquire, "perigo no compartimento durante a cirurgia");
        }

        // Ameaça imediata que não é da cirurgia (ex.: parada): primeiros socorros e volta; a trava continua.
        if (ctx.Now >= state.NextFirstAidCheck)
        {
            state.NextFirstAidCheck = ctx.Now + FirstAidCheckSeconds;
            if (AcquireStep.Select(ctx).Chosen is { } urgent && urgent.Finding.Threat >= TreatmentSelector.ImmediateThreat)
            {
                Deselect(ctx);
                return StepResult.Advance(SessionStep.Acquire, $"ameaça imediata durante a cirurgia: {urgent.Intervention.Id}");
            }
        }

        var next = Plan(procedure, state, patient);
        if (next.Kind == PlanKind.Done)
            return state.Closing is null ? Complete(ctx, state) : Abort(ctx, procedure, $"fechou: {state.Closing}");
        if (Approach(ctx) is { } moving) return moving;
        if (next.Kind == PlanKind.Maturing || ctx.Now - state.ActedAt < ActionSeconds) return Stay(ctx);
        var step = next.Step!;

        // O mod fechou sem curar (ex.: aorta no modo difícil do NT): repetir não muda, então não recomeça nesta rodada. Espera
        // o efeito assentar antes de concluir: o NT amputa um instante depois da sutura.
        if (state.Closing is null && ProcedurePlanner.ClosedWithoutCure(procedure, patient, state.Site, state.WasOpen))
            return ctx.Now - state.ActedAt < EvidenceSeconds ? Stay(ctx) : Abort(ctx, procedure, "o mod fechou sem curar", FailureMemory.ForTheRound);
        if (!state.Prepared && !state.WasOpen && Prepare(ctx, state, procedure, profile) is { } preparing) return preparing;
        if (state.Closing is null && step.NeedsAnesthesia && Anesthetize(ctx, state, procedure, profile, patient) is { } anesthesia) return anesthesia;
        return Act(ctx, state, procedure, profile, step, patient);
    }

    public void Exit(StepContext ctx)
    {
        Deselect(ctx);
        ctx.CancelChildren();
    }

    /// <summary>Fechando, só a sutura enquanto houver etapa aberta; senão, o planejador pelo estado do paciente.</summary>
    private static PlanState Plan(ProcedureDef procedure, SurgeryState state, PatientSnapshot patient) =>
        state.Closing is null ? ProcedurePlanner.Next(procedure, patient, state.Site)
        : procedure.Open(patient, state.Site) ? new PlanState(PlanKind.Step, ProcedurePlanner.Close(procedure))
        : new PlanState(PlanKind.Done, null);

    /// <summary>Kit e consumíveis de todas as etapas antes de abrir, numa viagem (os do mesmo armário vêm juntos).</summary>
    private static StepResult? Prepare(StepContext ctx, SurgeryState state, ProcedureDef procedure, ISurgeryProfile profile)
    {
        var needed = Needed(state, procedure, profile);
        foreach (var ids in needed)
            switch (Obtain(ctx, state, ids, needed, out _))
            {
                case Supply.Fetching: return StepResult.Running();
                case Supply.Missing:
                    Speech.SurgeryNeeds(ctx.Medic, ctx.Patient, ids[0]);
                    return Abort(ctx, procedure, $"sem {ids[0]} para operar");
            }
        state.Prepared = true;
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia: material pronto ({string.Join(", ", needed.Select(ids => ids[0]))})");
        return null;
    }

    private static List<string[]> Needed(SurgeryState state, ProcedureDef procedure, ISurgeryProfile profile)
    {
        var needed = procedure.Steps.Where(s => s.Action == StepAction.Item).Select(s => s.Tools).ToList();
        if (procedure.Steps.Any(s => s.Action == StepAction.KitTool)) needed.Insert(0, [profile.KitItemId]);
        if (state.NeedsPropofol) needed.Add([profile.AnestheticItemId]);
        if (state.NeedsAnalgesia) needed.Add([profile.AnalgesicItemId]);
        return needed;
    }

    /// <summary>
    /// Antes de uma etapa que pede o paciente operável: o mod exige analgesia ou inconsciência, e acordado o longo só com anestesia
    /// segura. Com o local aberto não espera anestésico (AnesthesiaPlan): dá o analgésico ou fecha.
    /// </summary>
    private static StepResult? Anesthetize(StepContext ctx, SurgeryState state, ProcedureDef procedure, ISurgeryProfile profile, PatientSnapshot patient)
    {
        // Os itens só são procurados se a decisão depender deles: a espera pela anestesia roda a cada quadro.
        IReadOnlyList<ItemOption>? items = null;
        // A mesma droga dos primeiros socorros passa pelas mesmas travas (overdose, dose recente, entrega pendente).
        var medic = DutyReader.MedicProfileOf(ctx.Medic, ctx.Patient, ctx.Manager);
        bool Has(string id) => (items ??= SurgeryReader.Items(ctx)).Any(o => o.ItemId == id && o.Ready)
            && DrugGuard.Refusal(ctx.Round.ActiveCatalog, id, patient, medic, ctx.Round.Doses, ctx.Now) is null;
        var shortProcedure = procedure.ShockLoad < ProcedureSelector.AwakeShockLimit;
        var action = AnesthesiaPlan.Decide(profile, patient, Unconscious(patient), shortProcedure, procedure.Open(patient, state.Site), Has,
            medicating: ctx.Now - state.MedicatedAt < MedicationSeconds);
        if (action != AnesthesiaAction.Wait) state.AnesthesiaWaitSince = null;
        switch (action)
        {
            case AnesthesiaAction.Ready:
                return null;
            case AnesthesiaAction.Wait:
                // Espera legítima (o anestésico está agindo): o mandato não vence por falta de marco, até o teto.
                state.AnesthesiaWaitSince ??= ctx.Now;
                if (ctx.Now - state.AnesthesiaWaitSince < AnesthesiaWaitSeconds) ctx.Round.Ownership.KeepAlive(ctx.Session.Key, ctx.Now);
                return Stay(ctx);
            case AnesthesiaAction.Close:
                StartClosing(ctx, state, "paciente acordado com o local aberto");
                return StepResult.Running();
            case AnesthesiaAction.Unavailable:
                Speech.SurgeryNeeds(ctx.Medic, ctx.Patient, shortProcedure ? profile.AnalgesicItemId : profile.AnestheticItemId);
                StartClosing(ctx, state, "sem anestesia");
                return StepResult.Running();
        }
        if (ctx.Now - state.MedicatedAt < MedicationSeconds) return Stay(ctx);
        var drug = action == AnesthesiaAction.GiveAnesthetic ? profile.AnestheticItemId : profile.AnalgesicItemId;
        switch (Obtain(ctx, state, [drug], null, out var item))
        {
            case Supply.Fetching: return StepResult.Running();
            case Supply.Missing: return Stay(ctx);
        }
        if (Approach(ctx) is { } moving) return moving;
        ctx.Medic.SelectCharacter(ctx.Patient);
        item!.ApplyTreatment(ctx.Medic, ctx.Patient, LimbMap.FindLimb(ctx.Patient, BodySite.Body));
        state.MedicatedAt = ctx.Now;
        // No mesmo histórico dos primeiros socorros: a morfina da cirurgia conta para a janela e a entrega deles.
        if (DrugGuard.InterventionFor(ctx.Round.ActiveCatalog, drug) is { } shared)
            ctx.Round.Doses.MarkTriggered(ctx.Round.Doses.Record(ctx.Patient.ID, ctx.Medic.ID, shared.Id, BodySite.Body, shared.DeliverySeconds,
                Runtime.Probe?.UpdateIntervalSeconds ?? 2, ctx.Now).Id, ctx.Now);
        ctx.Round.Ownership.ReportTriggered(ctx.Session.Key, ctx.Now);
        ctx.Round.RequestRefresh(ctx.Patient.ID);
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia: aplicou {drug}");
        return StepResult.Running();
    }

    private static StepResult Act(StepContext ctx, SurgeryState state, ProcedureDef procedure, ISurgeryProfile profile, ProcedureStep step, PatientSnapshot patient)
    {
        Item? item = null;
        var supply = step.Action == StepAction.KitTool ? Obtain(ctx, state, [profile.KitItemId], null, out _) : Obtain(ctx, state, step.Tools, null, out item);
        if (supply == Supply.Fetching) return StepResult.Running();
        if (supply == Supply.Missing)
        {
            var what = step.Action == StepAction.KitTool ? profile.KitItemId : step.Tools[0];
            Speech.SurgeryNeeds(ctx.Medic, ctx.Patient, what);
            if (state.Closing is not null) return Abort(ctx, procedure, $"sem {what} para fechar");
            StartClosing(ctx, state, $"sem {what}");
            return StepResult.Running();
        }
        if (Approach(ctx) is { } moving) return moving;

        ctx.Medic.SelectCharacter(ctx.Patient);
        if (step.Action == StepAction.KitTool)
        {
            if (!Runtime.Surgery!.UseKitTool(ctx.Medic, ctx.Patient, state.Site, step.Tools[0], out var refusal))
            {
                if (refusal == NtSurgeryPort.TooSoon) return StepResult.Running();
                if (!Runtime.Surgery.Available) StartClosing(ctx, state, "cirurgia indisponível");
                return Failed(ctx, state, step.Id, refusal ?? "recusado") ?? StepResult.Running();
            }
        }
        else item!.ApplyTreatment(ctx.Medic, ctx.Patient, LimbMap.FindLimb(ctx.Patient, state.Site));

        if (!state.Acted) Speech.Operating(ctx.Medic, ctx.Patient, state.Closing is null ? procedure.Id : CloseSpeechId);
        state.Acted = true;
        state.PendingStep = step.Id;
        state.PendingProgress = step.Progress?.Invoke(patient, state.Site) ?? 0;
        state.ActedAt = ctx.Now;
        ctx.Round.RequestRefresh(ctx.Patient.ID);
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia: {step.Id} em {state.Site}");
        return StepResult.Running();
    }

    /// <summary>Uma etapa sem efeito: tenta de novo; na segunda, fecha. Se nem fechar deu, encerra (o paciente aberto vira achado).</summary>
    private static StepResult? Failed(StepContext ctx, SurgeryState state, string stepId, string reason)
    {
        state.Failures = state.FailedStep == stepId ? state.Failures + 1 : 1;
        state.FailedStep = stepId;
        state.ActedAt = ctx.Now;
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia: {stepId} falhou ({reason}; {state.Failures}ª vez)");
        if (state.Failures < MaxStepFailures) return null;
        if (state.Closing is not null) return Abort(ctx, ctx.Round.ActiveCatalog.FindProcedure(state.ProcedureId)!, $"não conseguiu fechar ({reason})");
        StartClosing(ctx, state, $"{stepId} falhou {MaxStepFailures} vezes");
        return null;
    }

    private static void StartClosing(StepContext ctx, SurgeryState state, string reason)
    {
        state.Closing = reason;
        (state.FailedStep, state.Failures) = (null, 0);
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"cirurgia: fechando ({reason})");
    }

    /// <summary>
    /// O item com o cirurgião, ou a busca dele no submarino (sempre o mesmo alvo até pegar). Do mesmo armário leva junto os
    /// outros de <paramref name="alsoNeeded"/>.
    /// </summary>
    private static Supply Obtain(StepContext ctx, SurgeryState state, string[] ids, List<string[]>? alsoNeeded, out Item? item)
    {
        item = Carried(ctx.Medic, ids);
        if (item is not null) return Supply.Ready;
        var target = state.FetchTarget is { } id && ItemFinder.Resolve(id) is { Removed: false } known && ids.Contains(known.Prefab.Identifier.Value) ? known : null;
        if (target is null)
        {
            var option = SurgeryReader.Items(ctx).Where(o => ids.Contains(o.ItemId) && o.Source == ItemSource.World && o.ItemEntityId is not null)
                .MinBy(o => o.SecondsToHand);
            target = option is null ? null : ItemFinder.Resolve(option.ItemEntityId!.Value);
            if (target is null) return Supply.Missing;
            state.FetchTarget = target.ID;
        }
        var result = ItemFetch.Fetch(ctx, target, out var shelf);
        if (result == FetchResult.Walking) return Supply.Fetching;
        state.FetchTarget = null;
        ctx.CancelChildren();
        if (result != FetchResult.Taken)
        {
            ctx.Round.Failures.Remember(FailureMemory.UnreachableItem(ctx.Medic.ID, target.ID), ctx.Now, FailureMemory.TtlSeconds);
            ctx.Round.Reservations.Release(target.ID, ctx.Session.Key);
            return Supply.Fetching;
        }
        if (alsoNeeded is not null && shelf?.Owner is Item) TakeAlong(ctx, shelf, alsoNeeded);
        item = target;
        return Supply.Ready;
    }

    private static void TakeAlong(StepContext ctx, Inventory shelf, List<string[]> needed)
    {
        foreach (var ids in needed)
        {
            if (Carried(ctx.Medic, ids) is not null) continue;
            var extra = shelf.AllItems.FirstOrDefault(i => ids.Contains(i.Prefab.Identifier.Value)
                && ItemFinder.IsSafeToTake(ctx.Medic, i, ctx.Round, ctx.Session.Key, ctx.Now, requireReach: true));
            if (extra is not null && ItemFinder.StoreItem(ctx.Medic, extra))
                ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"levou junto: {extra.Name}");
        }
    }

    private static Item? Carried(Character medic, string[] ids) =>
        medic.Inventory.AllItems.SelectMany(i => i.ContainedItems.Prepend(i))
            .FirstOrDefault(i => !i.Removed && i.Condition > 0 && ids.Contains(i.Prefab.Identifier.Value));

    private static StepResult? Approach(StepContext ctx)
    {
        if (Vector2.Distance(ctx.Medic.WorldPosition, ctx.Patient.WorldPosition) <= PositionStep.Reach) return null;
        Deselect(ctx);
        var walk = ctx.RunChild("goto-patient-surgery", () =>
            new AIObjectiveGoTo(ctx.Patient, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier) { CloseEnough = PositionStep.Reach });
        if (walk == ChildState.Running) return StepResult.Running();
        ctx.CancelChildren();
        if (walk == ChildState.Completed) return StepResult.Running();
        ctx.Round.Failures.Remember(FailureMemory.Unreachable(ctx.Medic.ID, ctx.Patient.ID), ctx.Now, FailureMemory.TtlSeconds);
        return StepResult.Fail("inalcançável durante a cirurgia");
    }

    /// <summary>Espera ao lado (maturação de uma etapa, efeito do anestésico, intervalo entre ações).</summary>
    private static StepResult Stay(StepContext ctx) => Approach(ctx) ?? StepResult.Running();

    private static StepResult Complete(StepContext ctx, SurgeryState state)
    {
        if (state.Acted) Speech.SurgeryDone(ctx.Medic, ctx.Patient);
        return Finish(ctx, $"cirurgia concluída: {state.ProcedureId}");
    }

    /// <summary>Encerra sem concluir: o procedimento não recomeça neste paciente por um tempo (laço abrir/fechar).</summary>
    private static StepResult Abort(StepContext ctx, ProcedureDef procedure, string reason, double ttlSeconds = FailureMemory.ProcedureTtlSeconds)
    {
        ctx.Round.Failures.Remember(FailureMemory.FailedProcedure(ctx.Patient.ID, procedure.Id), ctx.Now, ttlSeconds);
        return Finish(ctx, $"cirurgia encerrada: {reason}");
    }

    private static StepResult Finish(StepContext ctx, string reason)
    {
        ctx.Session.Surgery = null;
        Deselect(ctx);
        return StepResult.Advance(SessionStep.Acquire, reason);
    }

    /// <summary>O jogador assumiu ou mandou aguardar: sai sem fechar, e a sessão termina.</summary>
    private static StepResult Leave(StepContext ctx, string reason)
    {
        ctx.Session.Surgery = null;
        Deselect(ctx);
        return StepResult.Cancel(reason);
    }

    private static bool Unconscious(PatientSnapshot patient) => Runtime.Profile?.Unconscious(patient) ?? !patient.Vitals.Conscious;

    private static void Deselect(StepContext ctx)
    {
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
    }
}
