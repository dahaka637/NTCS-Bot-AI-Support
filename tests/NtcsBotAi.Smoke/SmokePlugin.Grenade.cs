using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Modo granada (NTCSBOTAI_SMOKE=granada): um tripulante sozinho no compartimento mais longe do médico é atingido em cheio
/// por uma granada de fragmentação (a mesma explosão do item do jogo; o próprio paciente como causador). O harness registra
/// a linha do tempo: ferimentos, achados, escolhas, quem foi atribuído, o que cada um fez e o desfecho.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double GrenadeSeconds = 150;
    private const double GrenadeReportSeconds = 5;

    private static readonly bool GrenadeMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") == "granada";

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
            Say("granada: INCONCLUSIVO, sem tripulante");
            Finish();
            return;
        }
        // Sozinho, longe de todos: o compartimento seco mais distante do médico (ou da tripulação, sem médico) e sem ninguém dentro.
        var anchor = medics.FirstOrDefault() ?? Bots().First(b => b != grenadePatient);
        var target = Hull.HullList
            .Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Height >= 150 && h.WaterPercentage < 10
                && !Character.CharacterList.Any(c => c != grenadePatient && c.CurrentHull == h))
            .MaxBy(h => Vector2.Distance(h.WorldPosition, anchor.WorldPosition));
        if (target is not null) grenadePatient.TeleportTo(new Vector2(target.WorldPosition.X, target.WorldRect.Y - target.Rect.Height + 60));
        Say($"granada: paciente {grenadePatient.Name} ({grenadePatient.Info?.Job?.Name}), levado para {target?.DisplayName ?? "o mesmo lugar"}");
        foreach (var bot in Bots().Where(b => b != grenadePatient))
            Say($"granada: tripulante {bot.Name} ({bot.Info?.Job?.Name}), medicina {bot.GetSkillLevel("medical".ToIdentifier()):0}, a {Vector2.Distance(bot.WorldPosition, grenadePatient.WorldPosition) / 100:0} m, em {bot.CurrentHull?.DisplayName}");
        var census = CensusItems.Select(id => (id, n: Item.ItemList.Count(i => i.Prefab.Identifier == id && i.Submarine == Submarine.MainSub && !i.Removed)));
        Say($"granada: itens no submarino: {string.Join(", ", census.Select(c => $"{c.id} {c.n}"))}");
        foreach (var medic in medics)
            Say($"granada: inventário de {medic.Name}: {string.Join(", ", medic.Inventory.AllItems.Select(i => i.Prefab.Identifier.Value))}");
        grenadeAt = now;
    }

    private void TickGrenade(double now)
    {
        if (grenadePatient is not { } patient) return;
        var t = now - grenadeAt;
        // Explode um segundo depois do teleporte, já no compartimento novo.
        if (t >= 1 && !exploded)
        {
            exploded = true;
            var element = ItemPrefab.Prefabs["fraggrenade"].ConfigElement.Descendants().First(e => e.Name.LocalName.Equals("Explosion", StringComparison.OrdinalIgnoreCase));
            new Explosion(element, "smoke").Explode(patient.WorldPosition, null, attacker: patient);
            Say($"granada: explodiu em {patient.Name} (em {patient.CurrentHull?.DisplayName})");
            nextGrenadeReport = now + 1;
            return;
        }
        if (!exploded) return;

        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name)))
                if (seenTrace.Add($"{bot.ID}|{line}")) Say($"granada: [{bot.Name}] {line}");

        if (patient.IsDead && grenadeDeathAt < 0)
        {
            grenadeDeathAt = now;
            Say($"granada: {patient.Name} MORREU em t={t - 1:0} s; causa: {patient.CauseOfDeath?.Type} {patient.CauseOfDeath?.Affliction?.Identifier}");
        }
        if (now >= nextGrenadeReport)
        {
            var first = nextGrenadeReport <= grenadeAt + 2;
            nextGrenadeReport = now + GrenadeReportSeconds;
            ReportGrenade(patient, t - 1, full: first);
        }
        if (t - 1 >= GrenadeSeconds || grenadeDeathAt >= 0 && now - grenadeDeathAt >= 5)
        {
            Say($"granada: FIM: {patient.Name} {(patient.IsDead ? "morto" : "vivo")} em t={t - 1:0} s");
            ReportGrenade(patient, t - 1, full: true);
            foreach (var line in NtcsBotAi("PatientLines", patient.Name).Where(l => l.StartsWith("tentativa"))) Say($"granada: {line}");
            Finish();
        }
    }

    private bool exploded;

    private void ReportGrenade(Character patient, double t, bool full)
    {
        var vitals = VitalIds.Select(id => (id, s: patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == id).Sum(a => a.Strength)))
            .Where(v => v.s >= 0.5f).Select(v => $"{v.id} {v.s:0}");
        Say($"granada: t={t:0} s: vivo {!patient.IsDead}, consciente {!patient.IsUnconscious}, vitalidade {patient.Vitality:0}; {string.Join(", ", vitals)}");
        if (full)
        {
            var injuries = patient.CharacterHealth.GetAllAfflictions(a => a.Strength >= 1 && !VitalIds.Contains(a.Identifier.Value))
                .Select(a => $"{a.Identifier} {a.Strength:0}{(patient.CharacterHealth.GetAfflictionLimb(a) is { } limb ? $"@{limb.type}" : "")}");
            Say($"granada: t={t:0} s: ferimentos: {string.Join(", ", injuries)}");
        }
        var lines = NtcsBotAi("PatientLines", patient.Name).ToList();
        Say($"granada: t={t:0} s: {lines.FirstOrDefault()}");
        Say($"granada: t={t:0} s: achados: {string.Join("; ", lines.Where(l => l.StartsWith("achado:")).Select(l => l["achado: ".Length..]))}");
        foreach (var line in lines.Where(l => l.StartsWith("última escolha") || l.StartsWith("rejeitada"))) Say($"granada: t={t:0} s: {line}");
        foreach (var line in NtcsBotAi("StatusLines").Where(l => (l.StartsWith("posses") || l.StartsWith("atribuições") || l.StartsWith("médico substituto")) && l.Contains(patient.Name)))
            Say($"granada: t={t:0} s: {line}");
        foreach (var medic in Bots().Where(IsMedic))
            Say($"granada: t={t:0} s: médico {medic.Name} a {Vector2.Distance(medic.WorldPosition, patient.WorldPosition) / 100:0} m, objetivo atual: {((HumanAIController)medic.AIController).ObjectiveManager.CurrentObjective?.DebugTag ?? "nenhum"}");
    }
}
