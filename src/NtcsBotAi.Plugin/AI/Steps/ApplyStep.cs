using Barotrauma;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>
/// Seleciona o paciente, espera o tempo de aplicação e aplica pela API pública do jogo (<c>Item.ApplyTreatment</c>),
/// revalidando a cada quadro. A tentativa é registrada imediatamente antes de aplicar (ADR-0007).
/// </summary>
internal sealed class ApplyStep : IStepHandler
{
    public SessionStep Step => SessionStep.Apply;

    public void Enter(StepContext ctx) => ctx.Session.ApplyStartedAt = null;

    public StepResult Tick(StepContext ctx)
    {
        var session = ctx.Session;
        if (session.Current is not { } chosen) return StepResult.Advance(SessionStep.Acquire, "sem escolha");
        var item = chosen.Item?.ItemEntityId is { } id ? ItemFinder.Resolve(id) : null;
        // Revalida a cada quadro, inclusive no último: o mundo muda durante a espera.
        if (Problem(ctx, item) is { } problem)
        {
            session.Current = null;
            return StepResult.Advance(SessionStep.Acquire, problem);
        }
        if (session.ApplyStartedAt is null)
        {
            ctx.Medic.SelectCharacter(ctx.Patient);
            session.ApplyStartedAt = ctx.Now;
            if (ctx.Round.AssessmentOf(ctx.Patient.ID)?.Category == TriageCategory.Immediate) Speech.Immediate(ctx.Medic, ctx.Patient, chosen);
            return StepResult.Running();
        }
        if (ctx.Now - session.ApplyStartedAt < chosen.Intervention.ApplySeconds) return StepResult.Running();
        // Última conferência clínica, com leitura nova: outro socorrista pode ter resolvido o achado, ou surgiu contraindicação
        // ou dose recente durante a busca (03 §4).
        ctx.Round.RefreshNow(ctx.Patient);
        if (!TreatmentSelector.StillViable(AcquireStep.Select(ctx), chosen, readyToApply: true))
        {
            session.Current = null;
            return StepResult.Advance(SessionStep.Acquire, "a escolha deixou de valer na leitura atual");
        }

        var before = PatientReader.Read(ctx.Patient, ctx.Now);
        var chargeBefore = Runtime.Inspector?.Charge(item!);
        session.AttemptId = ctx.Round.Doses.Record(ctx.Patient.ID, ctx.Medic.ID, chosen.Intervention.Id, chosen.Site,
            chosen.Intervention.DeliverySeconds, Runtime.Probe?.UpdateIntervalSeconds ?? 2, ctx.Now).Id;
        session.AppliedAt = ctx.Now;
        item!.ApplyTreatment(ctx.Medic, ctx.Patient, LimbMap.FindLimb(ctx.Patient, chosen.Site));
        ctx.Round.ExpectEvidence(new PendingEvidence(session.AttemptId.Value, session.Key, chosen, before, ctx.Now, chargeBefore));
        ctx.Round.RequestRefresh(ctx.Patient.ID);
        return StepResult.Advance(SessionStep.Verify, $"aplicou {chosen.Intervention.Id} em {chosen.Site}");
    }

    public void Exit(StepContext ctx)
    {
        ctx.Session.ApplyStartedAt = null;
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
    }

    private static string? Problem(StepContext ctx, Item? item) =>
        ctx.Patient.IsDead || ctx.Patient.Removed ? "paciente morto"
        : !ctx.Round.Ownership.IsOwner(ctx.Session.Key) ? "posse perdida"
        : item is null || !ItemFinder.IsWithMedic(ctx.Medic, item) || item.Condition <= 0 ? "o item não está mais com o médico"
        : Vector2.Distance(ctx.Medic.WorldPosition, ctx.Patient.WorldPosition) > PositionStep.Reach * 1.5f ? "longe do paciente"
        : null;
}
