namespace NtcsBotAi;

/// <summary>Encerra o atendimento: solta a seleção do paciente. Guardar itens na mão chega com a Task 11.</summary>
internal sealed class ReleaseStep : IStepHandler
{
    public SessionStep Step => SessionStep.Release;

    public void Enter(StepContext ctx) { }

    public StepResult Tick(StepContext ctx)
    {
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
        return StepResult.Done("liberado");
    }

    public void Exit(StepContext ctx) => ctx.CancelChildren();
}
