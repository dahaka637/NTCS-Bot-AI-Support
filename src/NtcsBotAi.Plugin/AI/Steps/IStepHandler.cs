namespace NtcsBotAi;

/// <summary>
/// Um passo de execução do atendimento (ADR-0013). Sem estado próprio: tudo fica na sessão.
/// <see cref="Enter"/> e <see cref="Exit"/> são idempotentes; resultados esperados viram <see cref="StepResult"/>, nunca exceção.
/// </summary>
internal interface IStepHandler
{
    SessionStep Step { get; }

    void Enter(StepContext ctx);

    StepResult Tick(StepContext ctx);

    void Exit(StepContext ctx);
}

internal enum StepResultKind { Running, Advance, Done, Fail, Cancel }

internal readonly record struct StepResult(StepResultKind Kind, SessionStep Next, string Reason)
{
    internal static StepResult Running() => new(StepResultKind.Running, default, "");

    internal static StepResult Advance(SessionStep next, string reason) => new(StepResultKind.Advance, next, reason);

    internal static StepResult Done(string reason) => new(StepResultKind.Done, SessionStep.Done, reason);

    internal static StepResult Fail(string reason) => new(StepResultKind.Fail, default, reason);

    internal static StepResult Cancel(string reason) => new(StepResultKind.Cancel, default, reason);
}

/// <summary>Estado de um subobjetivo do jogo criado por um passo.</summary>
internal enum ChildState { Running, Completed, Failed }
