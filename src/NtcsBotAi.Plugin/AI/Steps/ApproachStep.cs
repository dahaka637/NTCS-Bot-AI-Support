using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Vai até o paciente. O progresso por faixa de distância é reportado no Update do objetivo, que roda todo quadro.</summary>
internal sealed class ApproachStep : IStepHandler
{
    private const float CloseEnoughDistance = 100;

    public SessionStep Step => SessionStep.Approach;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx) =>
        // Autocuidado: o "ir até" do jogo com o próprio bot como alvo nunca termina, e o atendimento ficava parado aqui.
        ctx.Patient == ctx.Medic ? StepResult.Advance(SessionStep.Acquire, "autocuidado")
        : ctx.RunChild("goto-patient", () =>
            new AIObjectiveGoTo(ctx.Patient, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier)
            {
                CloseEnough = CloseEnoughDistance,
            }) switch
        {
            ChildState.Completed => StepResult.Advance(SessionStep.Acquire, "chegou"),
            ChildState.Failed => Unreachable(ctx),
            _ => StepResult.Running(),
        };

    public void Exit(StepContext ctx) => ctx.CancelChildren();

    private static StepResult Unreachable(StepContext ctx)
    {
        ctx.Round.Failures.Remember(FailureMemory.Unreachable(ctx.Medic.ID, ctx.Patient.ID), ctx.Now, FailureMemory.TtlSeconds);
        Speech.Unreachable(ctx.Medic, ctx.Patient);
        return StepResult.Fail("inalcançável");
    }
}
