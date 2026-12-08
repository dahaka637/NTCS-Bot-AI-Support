using Barotrauma;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>Volta para perto do paciente (100 unidades) antes de aplicar.</summary>
internal sealed class PositionStep : IStepHandler
{
    internal const float Reach = 100;

    public SessionStep Step => SessionStep.Position;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx)
    {
        // Sem item (o RCP) o atendimento é contínuo; com item, uma aplicação.
        var next = ctx.Session.Current?.Item is null ? SessionStep.Cpr : SessionStep.Apply;
        if (Vector2.Distance(ctx.Medic.WorldPosition, ctx.Patient.WorldPosition) <= Reach) return StepResult.Advance(next, "ao lado do paciente");
        return ctx.RunChild("goto-patient-apply", () =>
                new AIObjectiveGoTo(ctx.Patient, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier) { CloseEnough = Reach }) switch
        {
            ChildState.Completed => StepResult.Advance(next, "ao lado do paciente"),
            ChildState.Failed => Unreachable(ctx),
            _ => StepResult.Running(),
        };
    }

    public void Exit(StepContext ctx) => ctx.CancelChildren();

    private static StepResult Unreachable(StepContext ctx)
    {
        ctx.Round.Failures.Remember(FailureMemory.Unreachable(ctx.Medic.ID, ctx.Patient.ID), ctx.Now, FailureMemory.TtlSeconds);
        return StepResult.Fail("inalcançável");
    }
}
