using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// RCP contínuo enquanto ele seguir sendo a melhor escolha: mantém o paciente selecionado e a animação de RCP a cada quadro.
/// A cada segundo reavalia; se outra opção vencer (ex.: um AED alcançável) ou a circulação voltar, larga o paciente.
/// As bombas viram marcos de progresso pelos hooks do jogo (RoundCoordinator.OnCpr).
/// </summary>
internal sealed class CprStep : IStepHandler
{
    private const double RecheckSeconds = 1;

    public SessionStep Step => SessionStep.Cpr;

    public void Enter(StepContext ctx)
    {
        // Longe dos jogadores, sem física completa não há animação de RCP.
        FullPhysics.Hold(ctx.Medic);
        ctx.Session.NextCprCheck = ctx.Now + RecheckSeconds;
        if (ctx.Session.Current is { } current) Speech.Immediate(ctx.Medic, ctx.Patient, current);
    }

    public StepResult Tick(StepContext ctx)
    {
        var session = ctx.Session;
        if (session.Current is not { } current) return StepResult.Advance(SessionStep.Acquire, "sem escolha");
        if (ctx.Patient.IsDead || ctx.Patient.Removed) return StepResult.Advance(SessionStep.Release, "paciente morto");
        if (ctx.Now >= session.NextCprCheck)
        {
            session.NextCprCheck = ctx.Now + RecheckSeconds;
            if (SecureStep.SuitNeedsAir(ctx) || ctx.Now >= session.SecureRetryAt && SecureStep.Needed(ctx.Medic, ctx.Patient))
            {
                session.Current = null;
                return StepResult.Advance(SessionStep.Acquire, "assegurar o paciente antes de continuar");
            }
            var selection = AcquireStep.Select(ctx);
            // Esperando outra opção sair da janela de nova dose: a RCP continua até lá.
            if (!selection.Waiting && (selection.Chosen is not { Item: null } chosen || chosen.Intervention.Id != current.Intervention.Id))
            {
                session.Current = null;
                return StepResult.Advance(SessionStep.Acquire, selection.Chosen is { } other ? $"melhor que RCP: {other.Intervention.Id}" : "RCP não é mais necessário");
            }
        }
        if (ctx.Medic.SelectedCharacter != ctx.Patient) ctx.Medic.SelectCharacter(ctx.Patient);
        ctx.Medic.AnimController.Anim = AnimController.Animation.CPR;
        return StepResult.Running();
    }

    public void Exit(StepContext ctx)
    {
        if (ctx.Medic.AnimController.Anim == AnimController.Animation.CPR) ctx.Medic.AnimController.Anim = AnimController.Animation.None;
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
    }
}
