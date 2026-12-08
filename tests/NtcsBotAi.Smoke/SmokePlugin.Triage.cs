using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Modo triagem (NTCSBOTAI_SMOKE=triagem ou triagem-sem-medico): três feridos no mesmo compartimento, longe de todos (a
/// distância não decide). Leve: sangramento pequeno. Grave recuperável: corte arterial e sangramento. À beira da morte:
/// parada cardíaca com dano neurológico 170 (morre antes de dar tempo de reverter a parada). Com um médico só, ou sem
/// nenhum (entra o substituto). O harness registra quem atendeu quem, em que ordem, e o desfecho.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double TriageSeconds = 150;
    private const double TriageReportSeconds = 10;

    private static readonly string? TriageMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") is var mode && mode is "triagem" or "triagem-sem-medico" ? mode : null;

    private readonly List<(string Label, Character Patient)> triagePatients = [];
    private readonly HashSet<string> seenTriageTrace = [];
    private double triageAt = -1;
    private double nextTriageReport;
    private bool triageInjured;

    private void StartTriage(double now)
    {
        var medics = Bots().Where(IsMedic).ToList();
        var keep = TriageMode == "triagem" ? medics.MaxBy(m => m.GetSkillLevel("medical".ToIdentifier())) : null;
        foreach (var medic in medics.Where(m => m != keep)) medic.Kill(CauseOfDeathType.Unknown, null);
        var crew = Crew().Take(3).ToList();
        if (crew.Count < 3 || TriageMode == "triagem" && keep is null)
        {
            Say($"triagem: INCONCLUSIVO, {crew.Count} tripulantes e médico {(keep is null ? "nenhum" : keep.Name)}");
            Finish();
            return;
        }
        // Os três no mesmo compartimento, o mais distante do médico (ou da tripulação), lado a lado.
        var anchor = keep ?? Bots().First(b => !crew.Contains(b));
        var hull = Hull.HullList
            .Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Width >= 300 && h.Rect.Height >= 150 && h.WaterPercentage < 10)
            .MaxBy(h => Vector2.Distance(h.WorldPosition, anchor.WorldPosition));
        string[] labels = ["leve", "grave", "beira da morte"];
        for (var i = 0; i < 3; i++)
        {
            if (hull is not null) crew[i].TeleportTo(new Vector2(hull.WorldPosition.X + (i - 1) * 80, hull.WorldRect.Y - hull.Rect.Height + 60));
            triagePatients.Add((labels[i], crew[i]));
        }
        GiveTourniquets(Bots());
        Say($"triagem: modo {TriageMode}; médico {(keep is null ? "nenhum (médicos mortos)" : $"{keep.Name}, medicina {keep.GetSkillLevel("medical".ToIdentifier()):0}")}; feridos em {hull?.DisplayName}");
        foreach (var (label, patient) in triagePatients)
            Say($"triagem: {label}: {patient.Name} ({patient.Info?.Job?.Name}), a {Vector2.Distance(patient.WorldPosition, anchor.WorldPosition) / 100:0} m de {anchor.Name}");
        triageAt = now;
    }

    private void TickTriage(double now)
    {
        if (triageAt < 0) return;
        var t = now - triageAt;
        // Fere um segundo depois do teleporte, já no compartimento novo.
        if (!triageInjured && t >= 1)
        {
            triageInjured = true;
            Injure(triagePatients[0].Patient, ("bleeding", LimbType.LeftArm, 15));
            Injure(triagePatients[1].Patient, ("arterialcut", LimbType.LeftArm, 60), ("bleeding", LimbType.RightLeg, 40));
            Injure(triagePatients[2].Patient, ("cardiacarrest", LimbType.Torso, 100), ("neurotrauma", LimbType.Head, 170), ("hypoxemia", LimbType.Torso, 100),
                ("bloodloss", LimbType.Torso, 80));
            Say("triagem: ferimentos aplicados (leve: sangramento 15; grave: corte arterial 60 e sangramento 40; beira da morte: parada cardíaca, dano neurológico 170, hipoxemia 100)");
            nextTriageReport = now + 2;
            return;
        }
        if (!triageInjured) return;

        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var line in FullTrace(bot))
                foreach (var (label, patient) in triagePatients.Where(p => line.Contains(p.Patient.Name)))
                    if ((line.Contains("atribuído") || line.Contains("aplicou") || line.Contains("nada acionável") || line.Contains("autocuidado") || line.Contains("veto"))
                        && seenTriageTrace.Add($"{bot.ID}|{line}"))
                        Say($"triagem: [{bot.Name}] ({label}) {line}");

        if (now >= nextTriageReport)
        {
            nextTriageReport = now + TriageReportSeconds;
            ReportTriage(t - 1);
        }
        if (t - 1 >= TriageSeconds || triagePatients.All(p => p.Patient.IsDead))
        {
            Say($"triagem: FIM em t={t - 1:0} s");
            ReportTriage(t - 1);
            foreach (var (label, patient) in triagePatients)
                Say($"triagem: desfecho {label}: {patient.Name} {(patient.IsDead ? $"MORTO ({patient.CauseOfDeath?.Type})" : "vivo")}, vitalidade {patient.Vitality:0}");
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
            Say($"triagem: t={t:0} s: {label}: {(patient.IsDead ? "MORTO" : "vivo")}; {lines.FirstOrDefault()}; {string.Join(", ", vitals)}");
            if (lines.FirstOrDefault(l => l.StartsWith("prognóstico")) is { } prognosis) Say($"triagem: t={t:0} s: {label}: {prognosis}");
        }
        foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("atribuições") || l.StartsWith("médico substituto")))
            Say($"triagem: t={t:0} s: {line}");
    }

    private static void Injure(Character patient, params (string Id, LimbType Limb, float Strength)[] injuries)
    {
        foreach (var (id, limbType, strength) in injuries)
            if (patient.AnimController.GetLimb(limbType) is { } limb && AfflictionPrefab.Prefabs.TryGet(id.ToIdentifier(), out var prefab))
                patient.CharacterHealth.ApplyAffliction(limb, prefab.Instantiate(strength));
    }
}
