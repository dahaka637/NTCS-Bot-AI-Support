using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// Objetivo de resgate do NtcsBotAi: escolhe pacientes e cria um <see cref="TreatPatientObjective"/> por paciente.
/// Nunca chama o <c>IsValidTarget</c> do jogo, que o Neurotrauma bloqueia (ADR-0002); as checagens de segurança
/// do jogo base são refeitas aqui com API pública (02 §6.4).
/// </summary>
internal sealed class MedicRescueAllObjective : AIObjectiveRescueAll
{
    private readonly Func<float> priority;

    public MedicRescueAllObjective(Character character, AIObjectiveManager objectiveManager, float priorityModifier)
        : base(character, objectiveManager, priorityModifier) => priority = ComputePriority;

    protected override bool RequireReports => false;

    protected override float IgnoreListClearInterval => 10f;

    protected override bool ResetWhenClearingIgnoreList => false;

    /// <summary>A instância autônoma cede para a instância de ordem do mesmo bot.</summary>
    internal bool IsCanonical =>
        objectiveManager.IsOrder(this)
        || objectiveManager.GetOrder<MedicRescueAllObjective>() is not { } order
        || order == this
        || order.Abandon
        || order.IsCompleted;

    internal bool IsOrderInstance => objectiveManager.IsOrder(this);

    protected override IEnumerable<Character> GetList() => Guard.Run<IEnumerable<Character>>("alvos",
        () => Character.CharacterList.Where(c => c.IsHuman && !c.IsDead && c.TeamID == character.TeamID).ToList(), []);

    protected override bool IsValidTarget(Character target) => Guard.Run("alvo", () => IsValid(target), false);

    protected override float GetPriority() => Guard.Run("prioridade", priority, 0f);

    protected override AIObjective ObjectiveConstructor(Character target) => Guard.Run<AIObjective?>("objetivo",
        () => Runtime.Round is { } round ? new TreatPatientObjective(character, target, objectiveManager, round, PriorityModifier) : null, null)!;

    public override void Reset() => Guard.Run("reset", () =>
    {
        Objectives.Clear();
        base.Reset();
    });

    /// <summary>O bot foi desviado para outra tarefa: os atendimentos desta instância ficam suspensos (02 §6.1).</summary>
    public override void OnDeselected()
    {
        Guard.Run("suspender", () =>
        {
            foreach (var child in Objectives.Values)
                if (child is TreatPatientObjective treat) treat.Suspend();
        });
        base.OnDeselected();
    }

    private bool IsValid(Character target)
    {
        if (Runtime.Round is not { } round || !Runtime.Active || Runtime.IsMultiplayerClient || !IsCanonical) return false;
        if (target.IsDead || target.Removed) return false;
        // Só o paciente que o despacho atribuiu a este bot (o despacho já aplica mandato e autocuidado).
        if (round.AssignedMedic(target.ID) != character.ID || !round.NeedsCare(target)) return false;
        if (round.Ownership.OwnerOf(target.ID) is { } owner && owner != character.ID) return false;
        var duty = DutyReader.Read(character, objectiveManager);
        if (Veto(target, duty) is { } veto)
        {
            // O despacho precisa saber: sem isto ele atribuiria o mesmo par vetado a cada segundo e ninguém atenderia.
            // Veto passageiro (fuga, combate, hostil) exclui por pouco tempo: 30 s deixavam o paciente sem o médico mais perto.
            round.Failures.Remember(FailureMemory.Unreachable(character.ID, target.ID), RoundCoordinator.Now,
                veto.Transient ? FailureMemory.TransientTtlSeconds : FailureMemory.TtlSeconds);
            round.Trace.Add(character.ID, target.ID, $"veto: {veto.Reason}");
            return false;
        }
        // A dupla expirada não é excluída aqui: o despacho a penaliza (Task 12).
        return !round.Failures.Has(FailureMemory.Unreachable(character.ID, target.ID), RoundCoordinator.Now)
            && !round.Failures.Has(FailureMemory.NothingActionable(character.ID, target.ID), RoundCoordinator.Now);
    }

    /// <summary>O despacho mudou a atribuição: reavalia os alvos no próximo quadro.</summary>
    internal void RefreshTargets() => targetUpdateTimer = 0;

    /// <summary>Checagens de segurança do jogo base (AIObjectiveRescueAll.IsValidTargetForAI), na ordem de 02 §6.4.</summary>
    private (string Reason, bool Transient)? Veto(Character target, DutyState duty)
    {
        if (target.CurrentHull is null) return duty.HasDivingProtection ? null : ("fora do sub sem proteção", false);
        if (character.Submarine is { } sub && !sub.IsEntityFoundOnThisSub(target.CurrentHull, includingConnectedSubs: true, allowDifferentTeam: false, allowDifferentType: true))
            return ("outro submarino", false);
        // Médico (ou substituto) sem traje não fica de fora: o "ir até" busca o equipamento de mergulho quando o caminho exige.
        // Fogo, e não-médico sem ordem, continuam vetados como no jogo base.
        if (!duty.HasRescueOrder && character.AIController is HumanAIController ai && ai.UnsafeHulls.Contains(target.CurrentHull) && !duty.HasDivingProtection
            && (MandatePolicy.For(duty, Runtime.Options) != Mandate.Full || target.CurrentHull.FireSources.Count > 0))
            return ("compartimento perigoso sem proteção", false);
        // Como no jogo base, só vale para o paciente ativo: incapacitado, o "fugir" que ficou no gerenciador dele não conta.
        if (target != character && !target.IsIncapacitated && target.AIController is HumanAIController targetAi
            && (targetAi.ObjectiveManager.HasActiveObjective<AIObjectiveCombat>() || targetAi.ObjectiveManager.HasActiveObjective<AIObjectiveFindSafety>()))
            return ("paciente em combate ou fugindo", true);
        if (Character.CharacterList.Any(c => c.CurrentHull == target.CurrentHull && !HumanAIController.IsFriendly(character, c) && HumanAIController.IsActive(c)))
            return ("hostil no compartimento", true);
        // O jogo base nunca socorre quem já o feriu, nem por acidente (granada, tiro perdido). Aqui só vale enquanto o bot
        // estiver em combate com o paciente, ou se o paciente ainda estiver de pé depois de ferir o médico.
        if (objectiveManager.Objectives.OfType<AIObjectiveCombat>().Any(c => c.Enemy == target && !c.Abandon && !c.IsCompleted))
            return ("em combate com o paciente", true);
        if (!target.IsIncapacitated && character.GetDamageDoneByAttacker(target) > 0) return ("o paciente atacou o médico", true);
        return null;
    }

    // A prioridade segue o paciente mais grave entre os alvos.
    // GetOrderPriority só vale para ordens: com outro objetivo, o jogo desreferencia null.
    private float ComputePriority()
    {
        var isOrder = objectiveManager.IsOrder(this);
        var duty = DutyReader.Read(character, objectiveManager);
        var category = Runtime.Round is { } round
            ? Targets.Select(t => round.AssessmentOf(t.ID)?.Category ?? TriageCategory.None).DefaultIfEmpty(TriageCategory.None).Max()
            : TriageCategory.None;
        var hasWork = category != TriageCategory.None;
        return PriorityPolicy.For(new PriorityInput(MandatePolicy.For(duty, Runtime.Options), category,
            IsSelf: false, HasExecutableWork: hasWork, IsOrder: isOrder, OrderPriority: isOrder ? objectiveManager.GetOrderPriority(this) : 0,
            RescuerIsMedic: duty.IsMedic, YieldToOrderInstance: !IsCanonical, OutsideUnprotected: duty.OutsideSub && !duty.HasDivingProtection,
            PatientOpen: Runtime.Round?.Operating(character.ID) == true));
    }
}
