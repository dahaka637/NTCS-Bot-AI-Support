using Barotrauma;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Supply conservation (ADR-0022), <c>NTCSBOTAI_SMOKE=conserve</c>: five crew members with plenty of supplies at hand, only the medics treating.
/// Expected: the small burn, the small bleed and the mild blood loss are observed and heal on their own with no item spent; the large burn
/// gets ointment and the real bleed a dressing.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double ConserveRunSeconds = 75;

    private static readonly bool ConserveMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") == "conserve";

    private static readonly string[] Dressings = ["bandage", "plastiseal", "suture", "antibiotic_glue"];

    private readonly List<(string Label, Character Patient, string[] Unwanted, string[] Expected)> conservePatients = [];
    private readonly HashSet<string> seenConserveTrace = [];
    private readonly Dictionary<string, List<string>> conserveApplied = [];
    private readonly HashSet<string> conserveObserved = [];
    private readonly List<Character> conserveMedics = [];
    private double conserveAt = -1;
    private bool conserveInjured;
    private double nextConserveReport;

    private void StartConserve(double now)
    {
        conserveMedics.AddRange(Bots().Where(IsMedic));
        var crew = Crew().Take(5).ToList();
        if (conserveMedics.Count == 0 || crew.Count < 5)
        {
            Say($"conserve: INCONCLUSIVE, {crew.Count} crew members and {conserveMedics.Count} medics");
            Finish();
            return;
        }
        // Only the medics treat: a conscious patient would dress their own wound before the observation is confirmed.
        SetNtcsBotAiSetting("nonMedic", false);
        SetNtcsBotAiSetting("selfCare", false);
        conservePatients.Add(("small burn", crew[0], ["ointment"], []));
        conservePatients.Add(("large burn", crew[1], [], ["ointment"]));
        conservePatients.Add(("small bleed", crew[2], Dressings, []));
        conservePatients.Add(("mild blood loss", crew[3], ["transfusion", "saline", "ringer"], []));
        conservePatients.Add(("real bleed", crew[4], [], Dressings));
        // Plenty at hand, so stock never decides: what is spent comes from the clinical rule alone.
        var medic = conserveMedics[0];
        foreach (var (item, count) in new[] { ("ointment", 8), ("antibleeding1", 8), ("antibloodloss2", 4) })
            for (var i = 0; i < count; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs[item], medic.Inventory);
        Say($"conserve: medics {string.Join(", ", conserveMedics.Select(m => m.Name))}");
        foreach (var (label, patient, _, _) in conservePatients) Say($"conserve: {label}: {patient.Name}");
        conserveAt = now;
    }

    private void TickConserve(double now)
    {
        if (conserveAt < 0) return;
        var t = now - conserveAt;
        if (!conserveInjured && t >= 2)
        {
            conserveInjured = true;
            Injure(conservePatients[0].Patient, ("burn", LimbType.LeftArm, 4));
            Injure(conservePatients[1].Patient, ("burn", LimbType.RightArm, 12));
            Injure(conservePatients[2].Patient, ("bleeding", LimbType.LeftArm, 3));
            Injure(conservePatients[3].Patient, ("bloodloss", LimbType.Torso, 20));
            Injure(conservePatients[4].Patient, ("bleeding", LimbType.RightLeg, 15));
            Say("conserve: injuries applied");
            nextConserveReport = now + 10;
            return;
        }
        if (!conserveInjured) return;

        foreach (var medic in conserveMedics)
            foreach (var line in FullTrace(medic))
            {
                if (!seenConserveTrace.Add($"{medic.ID}:{line}")) continue;
                foreach (var (label, patient, _, _) in conservePatients.Where(p => line.Contains(p.Patient.Name)))
                {
                    if (line.Contains("applied") || line.Contains("choice:") || line.Contains("nothing actionable")) Say($"conserve: [{medic.Name}] ({label}) {line}");
                    if (line.Contains("applied ") && line.Split("applied ")[1].Split(' ')[0] is var id)
                        (conserveApplied.TryGetValue(label, out var list) ? list : conserveApplied[label] = []).Add(id);
                }
            }
        foreach (var (label, patient, _, _) in conservePatients)
            foreach (var line in FullTrace(patient))
            {
                if (!seenConserveTrace.Add($"{patient.ID}:{line}")) continue;
                if (line.Contains("observ")) Say($"conserve: ({label}) {line}");
                // Pending counts: a small bleed may stop before the observation is confirmed.
                if (line.Contains("observing:") || line.Contains("observation pending:")) conserveObserved.Add(label);
            }

        if (now >= nextConserveReport)
        {
            nextConserveReport = now + 15;
            foreach (var (label, patient, _, _) in conservePatients)
                Say($"conserve: t={t - 2:0} s: {label}: " + string.Join(", ", new[] { "burn", "bleeding", "bloodloss", "ointmented", "bandaged" }
                    .Select(id => (id, s: Affliction(patient, id))).Where(v => v.s >= 0.1f).Select(v => $"{v.id} {v.s:0.#}")));
        }
        if (t - 2 < ConserveRunSeconds) return;

        Say($"conserve: END at t={t - 2:0} s");
        foreach (var line in NtcsBotAi("PatientLines", conservePatients[0].Patient.Name)) Say($"conserve: small burn: {line}");
        foreach (var (label, patient, unwanted, expected) in conservePatients)
        {
            var applied = conserveApplied.GetValueOrDefault(label) ?? [];
            var spent = applied.Where(unwanted.Contains).ToList();
            var got = expected.Length == 0 || applied.Any(expected.Contains);
            var ok = spent.Count == 0 && got;
            Say($"conserve: {label}: {(ok ? "ok" : "FAIL")}; applied: {(applied.Count == 0 ? "nothing" : string.Join(", ", applied))}"
                + (unwanted.Length > 0 ? $"; observed: {(conserveObserved.Contains(label) ? "yes" : "no")}" : "")
                + $"; now: {string.Join(", ", new[] { "burn", "bleeding", "bloodloss" }.Select(id => $"{id} {Affliction(patient, id):0.#}"))}");
        }
        Finish();
    }
}
