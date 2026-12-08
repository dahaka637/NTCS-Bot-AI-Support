using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Grenade mode (NTCSBOTAI_SMOKE=grenade): a crew member alone in the hull farthest from the medic is hit squarely
/// by a fragmentation grenade (the same explosion as the game item; the patient themselves as the attacker). The harness records
/// the timeline: injuries, findings, choices, who was assigned, what each one did and the outcome.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double GrenadeSeconds = 150;
    private const double GrenadeReportSeconds = 5;

    private static readonly bool GrenadeMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") == "grenade";

    private static readonly string[] CensusItems =
    [
        "tourniquet", "antibleeding1", "antibleeding2", "antibleeding3", "suture", "bvm", "oxygentank", "adrenaline", "aed",
        "defibrillator", "antibloodloss1", "ringerssolution", "antibloodloss2", "needle", "gypsum", "antidama1", "traumashears", "wrench",
    ];

    private static readonly string[] VitalIds =
    [
        "bloodloss", "hypoxemia", "respiratoryarrest", "cardiacarrest", "fibrillation", "bloodpressure", "oxygenlow", "traumaticshock", "neurotrauma",
    ];

    private Character? grenadePatient;
    private double grenadeAt = -1;
    private double nextGrenadeReport;
    private double grenadeDeathAt = -1;
    private readonly HashSet<string> seenTrace = [];

    private void StartGrenade(double now)
    {
        var medics = Bots().Where(IsMedic).ToList();
        grenadePatient = Crew().FirstOrDefault();
        if (grenadePatient is null)
        {
            Say("grenade: INCONCLUSIVE, no crew member");
            Finish();
            return;
        }
        // Alone, far from everyone: the dry hull farthest from the medic (or from the crew, with no medic) and with nobody inside.
        var anchor = medics.FirstOrDefault() ?? Bots().First(b => b != grenadePatient);
        var target = Hull.HullList
            .Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Height >= 150 && h.WaterPercentage < 10
                && !Character.CharacterList.Any(c => c != grenadePatient && c.CurrentHull == h))
            .MaxBy(h => Vector2.Distance(h.WorldPosition, anchor.WorldPosition));
        if (target is not null) grenadePatient.TeleportTo(new Vector2(target.WorldPosition.X, target.WorldRect.Y - target.Rect.Height + 60));
        Say($"grenade: patient {grenadePatient.Name} ({grenadePatient.Info?.Job?.Name}), taken to {target?.DisplayName ?? "the same place"}");
        foreach (var bot in Bots().Where(b => b != grenadePatient))
            Say($"grenade: crew member {bot.Name} ({bot.Info?.Job?.Name}), medical skill {bot.GetSkillLevel("medical".ToIdentifier()):0}, {Vector2.Distance(bot.WorldPosition, grenadePatient.WorldPosition) / 100:0} m away, in {bot.CurrentHull?.DisplayName}");
        var census = CensusItems.Select(id => (id, n: Item.ItemList.Count(i => i.Prefab.Identifier == id && i.Submarine == Submarine.MainSub && !i.Removed)));
        Say($"grenade: items in the submarine: {string.Join(", ", census.Select(c => $"{c.id} {c.n}"))}");
        foreach (var medic in medics)
            Say($"grenade: inventory of {medic.Name}: {string.Join(", ", medic.Inventory.AllItems.Select(i => i.Prefab.Identifier.Value))}");
        grenadeAt = now;
    }

    private void TickGrenade(double now)
    {
        if (grenadePatient is not { } patient) return;
        var t = now - grenadeAt;
        // Explodes one second after the teleport, already in the new hull.
        if (t >= 1 && !exploded)
        {
            exploded = true;
            var element = ItemPrefab.Prefabs["fraggrenade"].ConfigElement.Descendants().First(e => e.Name.LocalName.Equals("Explosion", StringComparison.OrdinalIgnoreCase));
            new Explosion(element, "smoke").Explode(patient.WorldPosition, null, attacker: patient);
            Say($"grenade: exploded on {patient.Name} (in {patient.CurrentHull?.DisplayName})");
            nextGrenadeReport = now + 1;
            return;
        }
        if (!exploded) return;

        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name)))
                if (seenTrace.Add($"{bot.ID}|{line}")) Say($"grenade: [{bot.Name}] {line}");

        if (patient.IsDead && grenadeDeathAt < 0)
        {
            grenadeDeathAt = now;
            Say($"grenade: {patient.Name} DIED at t={t - 1:0} s; cause: {patient.CauseOfDeath?.Type} {patient.CauseOfDeath?.Affliction?.Identifier}");
        }
        if (now >= nextGrenadeReport)
        {
            var first = nextGrenadeReport <= grenadeAt + 2;
            nextGrenadeReport = now + GrenadeReportSeconds;
            ReportGrenade(patient, t - 1, full: first);
        }
        if (t - 1 >= GrenadeSeconds || grenadeDeathAt >= 0 && now - grenadeDeathAt >= 5)
        {
            Say($"grenade: END: {patient.Name} {(patient.IsDead ? "dead" : "alive")} at t={t - 1:0} s");
            ReportGrenade(patient, t - 1, full: true);
            foreach (var line in NtcsBotAi("PatientLines", patient.Name).Where(l => l.StartsWith("attempt"))) Say($"grenade: {line}");
            Finish();
        }
    }

    private bool exploded;

    private void ReportGrenade(Character patient, double t, bool full)
    {
        var vitals = VitalIds.Select(id => (id, s: patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == id).Sum(a => a.Strength)))
            .Where(v => v.s >= 0.5f).Select(v => $"{v.id} {v.s:0}");
        Say($"grenade: t={t:0} s: alive {!patient.IsDead}, conscious {!patient.IsUnconscious}, vitality {patient.Vitality:0}; {string.Join(", ", vitals)}");
        if (full)
        {
            var injuries = patient.CharacterHealth.GetAllAfflictions(a => a.Strength >= 1 && !VitalIds.Contains(a.Identifier.Value))
                .Select(a => $"{a.Identifier} {a.Strength:0}{(patient.CharacterHealth.GetAfflictionLimb(a) is { } limb ? $"@{limb.type}" : "")}");
            Say($"grenade: t={t:0} s: injuries: {string.Join(", ", injuries)}");
        }
        var lines = NtcsBotAi("PatientLines", patient.Name).ToList();
        Say($"grenade: t={t:0} s: {lines.FirstOrDefault()}");
        Say($"grenade: t={t:0} s: findings: {string.Join("; ", lines.Where(l => l.StartsWith("finding:")).Select(l => l["finding: ".Length..]))}");
        foreach (var line in lines.Where(l => l.StartsWith("last choice") || l.StartsWith("rejected"))) Say($"grenade: t={t:0} s: {line}");
        foreach (var line in NtcsBotAi("StatusLines").Where(l => (l.StartsWith("ownership") || l.StartsWith("assignments") || l.StartsWith("acting medic")) && l.Contains(patient.Name)))
            Say($"grenade: t={t:0} s: {line}");
        foreach (var medic in Bots().Where(IsMedic))
            Say($"grenade: t={t:0} s: medic {medic.Name} {Vector2.Distance(medic.WorldPosition, patient.WorldPosition) / 100:0} m away, current objective: {((HumanAIController)medic.AIController).ObjectiveManager.CurrentObjective?.DebugTag ?? "none"}");
    }
}
