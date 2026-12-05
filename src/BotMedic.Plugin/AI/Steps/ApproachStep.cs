using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>Vai até o paciente. O progresso por faixa de distância é reportado no Update do objetivo, que roda todo quadro.</summary>
internal sealed class ApproachStep : IStepHandler
{
    private const float CloseEnoughDistance = 100;

    public SessionStep Step => SessionStep.Approach;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx) => ctx.RunChild("goto-patient", () =>
            new AIObjectiveGoTo(ctx.Patient, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier)
            {
                CloseEnough = CloseEnoughDistance,
            }) switch
    {
        ChildState.Completed => StepResult.Advance(SessionStep.Release, "chegou"), // temporário: na Task 11 avança para Acquire
        ChildState.Failed => Unreachable(ctx),
        _ => StepResult.Running(),
    };

    public void Exit(StepContext ctx) => ctx.CancelChildren();

    private static StepResult Unreachable(StepContext ctx)
    {
        ctx.Round.Failures.Remember(FailureMemory.Unreachable(ctx.Medic.ID, ctx.Patient.ID), ctx.Now, FailureMemory.TtlSeconds);
        return StepResult.Fail("inalcançável");
    }
}
