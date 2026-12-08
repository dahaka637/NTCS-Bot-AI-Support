using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Triage mode (NTCSBOTAI_SMOKE=triage or triage-no-medic): three wounded in the same hull, far from everyone (distance
/// does not decide). Minor: small bleeding. Severe but recoverable: arterial cut and bleeding. Near death:
/// cardiac arrest with neurological damage 170 (dies before the arrest can be reversed). With a single medic, or with
/// none (the acting medic steps in). The harness records who treated whom, in what order, and the outcome.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double TriageSeconds = 150;
    private const double TriageReportSeconds = 10;

    private static readonly string? TriageMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") is var mode && mode is "triage" or "triage-no-medic" ? mode : null;

    private readonly List<(string Label, Character Patient)> triagePatients = [];
    private readonly HashSet<string> seenTriageTrace = [];
    private double triageAt = -1;
    private double nextTriageReport;
    private bool triageInjured;

    private void StartTriage(double now)
    {
        var medics = Bots().Where(IsMedic).ToList();
        var keep = TriageMode == "triage" ? medics.MaxBy(m => m.GetSkillLevel("medical".ToIdentifier())) : null;
        foreach (var medic in medics.Where(m => m != keep)) medic.Kill(CauseOfDeathType.Unknown, null);
        var crew = Crew().Take(3).ToList();
        if (crew.Count < 3 || TriageMode == "triage" && keep is null)
        {
            Say($"triage: INCONCLUSIVE, {crew.Count} crew members and medic {(keep is null ? "none" : keep.Name)}");
            Finish();
            return;
        }
        // All three in the same hull, the one farthest from the medic (or from the crew), side by side.
        var anchor = keep ?? Bots().First(b => !crew.Contains(b));
        var hull = Hull.HullList
            .Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Width >= 300 && h.Rect.Height >= 150 && h.WaterPercentage < 10)
            .MaxBy(h => Vector2.Distance(h.WorldPosition, anchor.WorldPosition));
        string[] labels = ["minor", "severe", "near death"];
        for (var i = 0; i < 3; i++)
        {
            if (hull is not null) crew[i].TeleportTo(new Vector2(hull.WorldPosition.X + (i - 1) * 80, hull.WorldRect.Y - hull.Rect.Height + 60));
            triagePatients.Add((labels[i], crew[i]));
        }
        GiveTourniquets(Bots());
        Say($"triage: mode {TriageMode}; medic {(keep is null ? "none (medics dead)" : $"{keep.Name}, medical skill {keep.GetSkillLevel("medical".ToIdentifier()):0}")}; wounded in {hull?.DisplayName}");
        foreach (var (label, patient) in triagePatients)
            Say($"triage: {label}: {patient.Name} ({patient.Info?.Job?.Name}), {Vector2.Distance(patient.WorldPosition, anchor.WorldPosition) / 100:0} m from {anchor.Name}");
        triageAt = now;
    }

    private void TickTriage(double now)
    {
        if (triageAt < 0) return;
        var t = now - triageAt;
        // Injures one second after the teleport, already in the new hull.
        if (!triageInjured && t >= 1)
        {
            triageInjured = true;
            Injure(triagePatients[0].Patient, ("bleeding", LimbType.LeftArm, 15));
            Injure(triagePatients[1].Patient, ("arterialcut", LimbType.LeftArm, 60), ("bleeding", LimbType.RightLeg, 40));
            Injure(triagePatients[2].Patient, ("cardiacarrest", LimbType.Torso, 100), ("neurotrauma", LimbType.Head, 170), ("hypoxemia", LimbType.Torso, 100),
                ("bloodloss", LimbType.Torso, 80));
            Say("triage: injuries applied (minor: bleeding 15; severe: arterial cut 60 and bleeding 40; near death: cardiac arrest, neurological damage 170, hypoxemia 100)");
            nextTriageReport = now + 2;
            return;
        }
        if (!triageInjured) return;

        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var line in FullTrace(bot))
                foreach (var (label, patient) in triagePatients.Where(p => line.Contains(p.Patient.Name)))
                    if ((line.Contains("assigned") || line.Contains("applied") || line.Contains("nothing actionable") || line.Contains("self-care") || line.Contains("veto"))
                        && seenTriageTrace.Add($"{bot.ID}|{line}"))
                        Say($"triage: [{bot.Name}] ({label}) {line}");

        if (now >= nextTriageReport)
        {
            nextTriageReport = now + TriageReportSeconds;
            ReportTriage(t - 1);
        }
        if (t - 1 >= TriageSeconds || triagePatients.All(p => p.Patient.IsDead))
        {
            Say($"triage: END at t={t - 1:0} s");
            ReportTriage(t - 1);
            foreach (var (label, patient) in triagePatients)
                Say($"triage: outcome {label}: {patient.Name} {(patient.IsDead ? $"DEAD ({patient.CauseOfDeath?.Type})" : "alive")}, vitality {patient.Vitality:0}");
            Finish();
        }
    }

    private void ReportTriage(double t)
    {
        foreach (var (label, patient) in triagePatients)
        {
            var lines = NtcsBotAi("PatientLines", patient.Name).ToList();
            var vitals = new[] { "bloodloss", "neurotrauma", "cardiacarrest", "arterialcut" }
                .Select(id => (id, s: patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == id).Sum(a => a.Strength)))
                .Where(v => v.s >= 0.5f).Select(v => $"{v.id} {v.s:0}");
            Say($"triage: t={t:0} s: {label}: {(patient.IsDead ? "DEAD" : "alive")}; {lines.FirstOrDefault()}; {string.Join(", ", vitals)}");
            if (lines.FirstOrDefault(l => l.StartsWith("prognosis")) is { } prognosis) Say($"triage: t={t:0} s: {label}: {prognosis}");
        }
        foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("assignments") || l.StartsWith("acting medic")))
            Say($"triage: t={t:0} s: {line}");
    }

    private static void Injure(Character patient, params (string Id, LimbType Limb, float Strength)[] injuries)
    {
        foreach (var (id, limbType, strength) in injuries)
            if (patient.AnimController.GetLimb(limbType) is { } limb && AfflictionPrefab.Prefabs.TryGet(id.ToIdentifier(), out var prefab))
                patient.CharacterHealth.ApplyAffliction(limb, prefab.Instantiate(strength));
    }
}
