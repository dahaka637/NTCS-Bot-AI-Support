using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Objetivo de resgate do BotMedic: escolhe pacientes e cria um <see cref="TreatPatientObjective"/> por paciente.
/// Nunca chama o <c>IsValidTarget</c> do jogo, que o Neurotrauma bloqueia (ADR-0002).
/// </summary>
internal sealed class MedicRescueAllObjective : AIObjectiveRescueAll
{
    private readonly Func<float> priority;

    public MedicRescueAllObjective(Character character, AIObjectiveManager objectiveManager, float priorityModifier)
        : base(character, objectiveManager, priorityModifier) => priority = ComputePriority;

    protected override bool RequireReports => false;

    protected override float IgnoreListClearInterval => 10f;

    protected override bool ResetWhenClearingIgnoreList => false;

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

    private bool IsValid(Character target)
    {
        if (Runtime.Round is not { } round || !Runtime.Enabled || Runtime.IsMultiplayerClient) return false;
        if (target.IsDead || target.Removed || target.CurrentHull is null) return false;
        if (character.Submarine is { } sub && !sub.IsEntityFoundOnThisSub(target.CurrentHull, includingConnectedSubs: true)) return false;
        // Sem este filtro, um bot sem mandato pegaria a posse do paciente e travaria o médico.
        if (DutyReader.Mandate(character, objectiveManager.IsOrder(this)) != Mandate.Full) return false;
        if (!RoundCoordinator.NeedsCare(target)) return false;
        if (round.Ownership.OwnerOf(target.ID) is { } owner && owner != character.ID) return false;
        var now = RoundCoordinator.Now;
        // Até a Task 12 a dupla expirada fica excluída; depois vira penalidade no despacho.
        return !round.Failures.Has(FailureMemory.Unreachable(character.ID, target.ID), now)
            && !round.Failures.Has(FailureMemory.Expired(character.ID, target.ID), now);
    }

    // Temporário até a Task 9: sem avaliação clínica, todo alvo conta como urgente.
    // GetOrderPriority só vale para ordens: com outro objetivo, o jogo desreferencia null.
    private float ComputePriority()
    {
        var isOrder = objectiveManager.IsOrder(this);
        var hasWork = Targets.Count > 0 && Runtime.Round is not null;
        return PriorityPolicy.For(new PriorityInput(DutyReader.Mandate(character, isOrder), hasWork ? TriageCategory.Urgent : TriageCategory.None,
            IsSelf: false, HasExecutableWork: hasWork, IsOrder: isOrder, OrderPriority: isOrder ? objectiveManager.GetOrderPriority(this) : 0,
            RescuerIsMedic: DutyReader.IsMedic(character), YieldToOrderInstance: false, OutsideUnprotected: false));
    }
}
