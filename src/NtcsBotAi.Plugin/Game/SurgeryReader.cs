using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Lê do jogo o que a escolha e a execução da cirurgia precisam (desenho da cirurgia §7.2 e §7.4).</summary>
internal static class SurgeryReader
{
    /// <summary>Jogador médico em condições de operar: vivo, consciente e sem achado imediato ou urgente (§7.2).</summary>
    internal static bool AblePlayerMedic(Character reference, RoundCoordinator round, double now) =>
        Character.CharacterList.Any(c => c.IsPlayer && c.TeamID == reference.TeamID && !c.IsDead && DutyReader.IsMedicByJob(c)
            && !round.RecentlyIncapacitated(c, now) && round.AssessmentOf(c.ID)?.Category is not (TriageCategory.Immediate or TriageCategory.Urgent));

    /// <summary>Quem pode operar (§7.2), comparando com os bots da mesma equipe. Ninguém opera a si mesmo.</summary>
    internal static bool SurgeonAllowed(Character surgeon, Character patient, RoundCoordinator round, double now)
    {
        if (surgeon == patient) return false;
        var crew = Character.CharacterList.Where(c => !c.IsPlayer && c.IsHuman && c.TeamID == surgeon.TeamID && c.AIController is HumanAIController)
            .Select(c => Candidate(c, round, now)).ToList();
        return SurgeonPolicy.CanOperate(Candidate(surgeon, round, now), crew, AblePlayerMedic(surgeon, round, now));
    }

    /// <summary>Kit, anestésicos e consumíveis da cirurgia ao alcance do cirurgião (mão, inventário e mundo do submarino).</summary>
    internal static IReadOnlyList<ItemOption> Items(StepContext ctx) =>
        ItemFinder.Options(ctx.Medic, ctx.Round.SurgeryItemIds, ctx.Round, ctx.Session.Key, ctx.Now);

    internal static SurgeryContext Context(StepContext ctx, Assessment assessment, IReadOnlyList<ItemOption> items, ISurgeryProfile profile)
    {
        var patient = assessment.Snapshot;
        bool Has(string id) => items.Any(o => o.ItemId == id && o.Ready);
        return new SurgeryContext(
            SurgeonAllowed: SurgeonAllowed(ctx.Medic, ctx.Patient, ctx.Round, ctx.Now),
            PortAvailable: Runtime.Surgery?.Available == true,
            HasKit: Has(profile.KitItemId),
            HasItem: Has,
            Unconscious: Runtime.Profile?.Unconscious(patient) ?? !patient.Vitals.Conscious,
            AnesthesiaSafe: profile.AnesthesiaSafe(patient),
            PropofolAvailable: Has(profile.AnestheticItemId),
            AnalgesiaPossible: profile.CanOperateOn(patient) || Has(profile.AnalgesicItemId),
            PatientIsPlayer: ctx.Patient.IsPlayer,
            RecentlyFailed: id => ctx.Round.Failures.Has(FailureMemory.FailedProcedure(ctx.Patient.ID, id), ctx.Now),
            MayClose: DutyReader.Mandate(ctx.Medic, ctx.Manager) == Mandate.Full,
            AnesthesiaRising: profile.AnesthesiaRising(patient));
    }

    /// <summary>Etapas cirúrgicas presentes (força &gt; 0), em qualquer local.</summary>
    internal static HashSet<(string Id, BodySite Site)> Stages(PatientSnapshot patient, IReadOnlyList<string> stageIds) =>
        patient.Readings.Where(r => r.Strength > 0 && stageIds.Contains(r.Id)).Select(r => (r.Id, r.Site)).ToHashSet();

    /// <summary>Algum jogador está com o paciente selecionado (tratando, olhando ou arrastando).</summary>
    internal static bool PlayerSelecting(Character patient) => Character.CharacterList.Any(c => c.IsPlayer && c.SelectedCharacter == patient);

    private static SurgeonCandidate Candidate(Character c, RoundCoordinator round, double now) =>
        new(c.ID, DutyReader.IsMedicByJob(c), DutyReader.MedicalSkillOf(c), Available: !c.IsDead && !round.RecentlyIncapacitated(c, now));
}
