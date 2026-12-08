using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// Espera a conferência da evidência, que o coordenador faz para toda tentativa, com ou sem sessão (um bot desviado
/// ou reatribuído não perde a evidência), e volta a escolher. Sem evidência até o prazo, a tentativa fica incerta e o
/// bloqueio de dose a protege.
/// </summary>
internal sealed class VerifyStep : IStepHandler
{
    public SessionStep Step => SessionStep.Verify;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx)
    {
        var session = ctx.Session;
        if (session.AttemptId is not { } attemptId) return Next(ctx, "sem tentativa para conferir");
        return ctx.Round.Doses.StateOf(attemptId) == ExecutionState.Recorded && ctx.Now - session.AppliedAt <= RoundCoordinator.ExecutionBoundSeconds
            ? StepResult.Running()
            : Next(ctx, "evidência conferida");
    }

    public void Exit(StepContext ctx) { }

    private static StepResult Next(StepContext ctx, string reason)
    {
        ctx.Session.Current = null;
        ctx.Session.AttemptId = null;
        return StepResult.Advance(SessionStep.Acquire, reason);
    }
}
