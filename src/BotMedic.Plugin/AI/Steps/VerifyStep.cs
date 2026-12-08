using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Confere a evidência da aplicação na leitura seguinte do quadro (sem ler o jogo a cada quadro) e volta a escolher.
/// Sem evidência até o prazo, a tentativa fica incerta e o bloqueio de dose a protege.
/// </summary>
internal sealed class VerifyStep : IStepHandler
{
    public SessionStep Step => SessionStep.Verify;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx)
    {
        var session = ctx.Session;
        if (session.Current is not { } chosen || session.AttemptId is not { } attemptId || session.Before is not { } before)
            return Next(ctx, "sem tentativa para conferir");
        var after = ctx.Round.SnapshotOf(ctx.Patient.ID);
        if (after is null || after.Time <= session.AppliedAt) return StepResult.Running();

        var item = chosen.Item?.ItemEntityId is { } id ? ItemFinder.Resolve(id) : null;
        var consumed = item is null || item.Removed || item.Condition <= 0;
        var batteryDrop = item is not null && session.ChargeBefore is { } charge && Runtime.Inspector?.Charge(item) is { } now ? charge - now : 0;
        switch (chosen.Intervention.Evidence(new EvidenceInput(before, after, chosen.Site, consumed, batteryDrop)))
        {
            case ExecutionSignal.Triggered:
                ctx.Round.Doses.MarkTriggered(attemptId, ctx.Now);
                ctx.Round.Ownership.ReportTriggered(session.Key, ctx.Now);
                return Next(ctx, $"efeito confirmado: {chosen.Intervention.Id}");
            case ExecutionSignal.Failed:
                ctx.Round.Doses.MarkFailed(attemptId, ctx.Now);
                return Next(ctx, $"falhou: {chosen.Intervention.Id}");
        }
        return ctx.Now - session.AppliedAt > RoundCoordinator.ExecutionBoundSeconds
            ? Next(ctx, $"sem evidência: {chosen.Intervention.Id} (incerto)")
            : StepResult.Running();
    }

    public void Exit(StepContext ctx) { }

    private static StepResult Next(StepContext ctx, string reason)
    {
        ctx.Session.Current = null;
        ctx.Session.AttemptId = null;
        ctx.Session.Before = null;
        return StepResult.Advance(SessionStep.Acquire, reason);
    }
}
