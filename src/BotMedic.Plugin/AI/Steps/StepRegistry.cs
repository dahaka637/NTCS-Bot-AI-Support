namespace BotMedic;

/// <summary>Composição fixa dos passos na v1 (ADR-0013). Os handlers não têm estado.</summary>
internal static class StepRegistry
{
    private static readonly IStepHandler Approach = new ApproachStep();
    private static readonly IStepHandler Release = new ReleaseStep();

    internal static IStepHandler For(SessionStep step) => step switch
    {
        SessionStep.Approach => Approach,
        SessionStep.Release => Release,
        _ => throw new InvalidOperationException($"passo {step} ainda não implementado"),
    };
}
