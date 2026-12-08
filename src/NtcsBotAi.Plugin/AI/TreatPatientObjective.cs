using Barotrauma;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>
/// Atendimento de um paciente por um médico. Delega cada passo a um <see cref="IStepHandler"/> e hospeda os subobjetivos
/// do jogo que os passos pedem. Só a instância com a geração atual mexe na sessão (02 §6.1).
/// </summary>
internal sealed class TreatPatientObjective : AIObjective
{
    private readonly Character patient;
    private readonly AssignmentKey key;
    private readonly RoundCoordinator round;
    private readonly TreatmentSession session;
    private readonly int generation;
    private readonly StepContext context;
    private readonly Dictionary<string, Child> children = new();
    private readonly Action updateChecks;
    private readonly Action actStep;
    private readonly Func<float> priority;
    private SessionStep? entered;
    private bool done;

    private sealed class Child(AIObjective objective)
    {
        public AIObjective Objective { get; } = objective;
        public ChildState State = ChildState.Running;
    }

    public TreatPatientObjective(Character medic, Character patient, AIObjectiveManager manager, RoundCoordinator round, float priorityModifier)
        : base(medic, manager, priorityModifier)
    {
        // A falha de um filho (ex.: caminho impossível) é tratada pelo passo; sem isto o jogo abandonaria este objetivo.
        AbandonWhenCannotCompleteSubObjectives = false;
        this.patient = patient;
        this.round = round;
        key = new AssignmentKey(medic.ID, patient.ID);
        (session, generation, var reattached) = round.Attach(key);
        context = new StepContext(this, medic, patient, session, round, manager, priorityModifier);
        updateChecks = UpdateChecks;
        actStep = ActStep;
        priority = ComputePriority;
        if (round.Ownership.TryAcquire(key, RoundCoordinator.Now))
        {
            round.Trace.Add(medic.ID, patient.ID, reattached ? $"reanexado (geração {generation}, passo {session.Step})" : "atendimento iniciado");
            return;
        }
        round.Trace.Add(medic.ID, patient.ID, "posse de outro");
        Abandon = true;
    }

    public override Identifier Identifier { get; set; } = "ntcsbotai.treat".ToIdentifier();

    internal bool IsCurrent => round.IsCurrent(key, generation);

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);
        Guard.Run("objetivo", updateChecks);
    }

    protected override void Act(float deltaTime)
    {
        context.DeltaTime = deltaTime;
        Guard.Run("passo", actStep);
    }

    protected override bool CheckObjectiveState() => done;

    protected override float GetPriority() => Guard.Run("prioridade", priority, 0f);

    protected override void OnAbandon()
    {
        // Sessão encerrada de fora (degradado, desligado, posse perdida): nenhum bot fica segurando o paciente.
        Guard.Run("abandonar", () =>
        {
            CancelChildren();
            if (character.SelectedCharacter == patient) character.DeselectCharacter();
            FullPhysics.Release(character);
        });
        base.OnAbandon();
    }

    /// <summary>Cria o subobjetivo uma vez por chave e informa o estado dele. Recria se o jogo o tirou sem concluir (Reset).</summary>
    internal ChildState RunChild(string childKey, Func<AIObjective> factory)
    {
        if (children.TryGetValue(childKey, out var child) && (child.State != ChildState.Running || subObjectives.Contains(child.Objective)))
            return child.State;
        var entry = new Child(factory());
        entry.Objective.Completed += () => entry.State = ChildState.Completed;
        entry.Objective.Abandoned += () => entry.State = ChildState.Failed;
        children[childKey] = entry;
        AddSubObjective(entry.Objective);
        return ChildState.Running;
    }

    /// <summary>O bot foi desviado: só a instância atual suspende a sessão; solta a seleção do paciente.</summary>
    internal void Suspend()
    {
        if (!IsCurrent) return;
        round.Ownership.Suspend(key, RoundCoordinator.Now);
        if (character.SelectedCharacter == patient) character.DeselectCharacter();
        round.Trace.Add(key.MedicId, key.PatientId, "suspenso: o bot foi para outra tarefa");
    }

    internal void CancelChildren()
    {
        children.Clear();
        subObjectives.Clear();
    }

    private void UpdateChecks()
    {
        if (Abandon || done) return;
        round.NoteIncapacitated(patient, RoundCoordinator.Now);
        if (!IsCurrent)
        {
            // Substituída por outra instância ou sessão já encerrada: só larga os próprios filhos.
            Abandon = true;
            return;
        }
        var reason = patient.Removed || patient.IsDead ? "paciente morto"
            : !Runtime.Active ? "NtcsBotAi desligado"
            : !round.Ownership.IsOwner(key) ? "posse perdida"
            : null;
        if (reason is not null)
        {
            round.EndSession(key, generation, new SessionOutcome(OutcomeKind.Cancelled, reason));
            Abandon = true;
            return;
        }
        if (session.Step == SessionStep.Approach) ReportDistanceProgress();
    }

    // Só uma faixa de distância menor que a melhor já alcançada vira marco novo (02 §6.1).
    private void ReportDistanceProgress()
    {
        var bucket = (int)(Vector2.Distance(character.WorldPosition, patient.WorldPosition) / 100);
        if (bucket >= session.DistanceBucket) return;
        session.DistanceBucket = bucket;
        round.Ownership.ReportProgress(key, $"dist:{bucket}", RoundCoordinator.Now);
    }

    private void ActStep()
    {
        if (Abandon || done || !IsCurrent) return;
        // Primeira execução depois de uma suspensão: o mandato volta a ativo (sem efeito se não estava suspenso).
        round.Ownership.Resume(key, RoundCoordinator.Now);
        var handler = StepRegistry.For(session.Step);
        if (entered != session.Step)
        {
            entered = session.Step;
            session.StepStartedAt = RoundCoordinator.Now;
            round.Trace.Add(key.MedicId, key.PatientId, $"passo {session.Step}");
            handler.Enter(context);
        }

        var result = handler.Tick(context);
        if (result.Kind == StepResultKind.Running) return;
        handler.Exit(context);
        switch (result.Kind)
        {
            case StepResultKind.Advance:
                round.Trace.Add(key.MedicId, key.PatientId, result.Reason);
                session.Step = result.Next;
                break;
            case StepResultKind.Done:
                session.Step = SessionStep.Done;
                done = true;
                round.EndSession(key, generation, new SessionOutcome(OutcomeKind.Completed, result.Reason));
                break;
            default:
                round.EndSession(key, generation, new SessionOutcome(result.Kind == StepResultKind.Fail ? OutcomeKind.Failed : OutcomeKind.Cancelled, result.Reason));
                Abandon = true;
                break;
        }
    }

    private float ComputePriority()
    {
        if (Abandon || done || !IsCurrent) return 0;
        var category = round.AssessmentOf(patient.ID)?.Category ?? TriageCategory.None;
        return PriorityPolicy.For(new PriorityInput(DutyReader.Mandate(character, objectiveManager), category,
            IsSelf: patient == character, HasExecutableWork: category != TriageCategory.None, IsOrder: false, OrderPriority: 0,
            RescuerIsMedic: DutyReader.IsMedic(character), YieldToOrderInstance: false, OutsideUnprotected: false,
            PatientOpen: session.Surgery is { WasOpen: true }));
    }
}
