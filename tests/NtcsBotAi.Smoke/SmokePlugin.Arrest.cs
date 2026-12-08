using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Player reports (ADR-0020). Only one medic, the other medics dead.
/// <list type="bullet">
/// <item><c>NTCSBOTAI_SMOKE=arrest</c>: the patient has the Wait order and goes into cardiac and respiratory arrest with blood loss.
/// The medic has a loaded BVM and O− blood at hand. Expected: treatment despite the order and CPR with no interruption for ventilation or
/// transfusion for as long as the arrest lasts.</item>
/// <item><c>NTCSBOTAI_SMOKE=mass-casualty</c>: four wounded in different hulls (arrest; arterial cut; respiratory arrest sustained by
/// overdose, with the empty BVM from the cabinet and loose tanks; one in a coma in a flooded hull). Measures the first treatment of each, whether
/// the tank was loaded into the BVM and who survives.</item>
/// <item><c>NTCSBOTAI_SMOKE=refill</c>: fibrillation and respiratory arrest; the medic has an AED with an empty battery and a BVM with an empty
/// tank, with a loose battery and tank nearby. Expected: both swapped, and the shock and ventilation delivered with the new contents.</item>
/// <item><c>NTCSBOTAI_SMOKE=leg</c>: arterial cut on two legs, one torn off below the knee (as the grenade does) and one intact.
/// Expected: the tourniquet confirmed on both (player report: on the torn-off leg, NT received a null limb and the bot repeated every 30 s).</item>
/// </list>
/// </summary>
public sealed partial class SmokePlugin
{
    private const double ArrestRunSeconds = 120;
    private const double MassRunSeconds = 180;

    private static readonly string? ArrestMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") is var mode && mode is "arrest" or "mass-casualty" or "refill" or "leg" ? mode : null;

    private readonly List<(string Label, Character Patient)> arrestPatients = [];
    private readonly HashSet<string> seenArrestTrace = [];
    private readonly Dictionary<string, double> firstCare = [];
    private Character? arrestMedic;
    private double arrestAt = -1;
    private double nextArrestReport;
    private bool arrestInjured;
    private int cprInterruptions;
    private Hull? floodedHull;
    private bool tankLoaded;
    private bool batteryLoaded;
    private bool shocked;
    private bool ventilated;
    private readonly HashSet<string> tourniquetConfirmed = [];
    private readonly Dictionary<string, int> tourniquetUncertain = [];

    private void StartArrest(double now)
    {
        var medics = Bots().Where(IsMedic).ToList();
        arrestMedic = medics.MaxBy(m => m.GetSkillLevel("medical".ToIdentifier()));
        foreach (var medic in medics.Where(m => m != arrestMedic)) medic.Kill(CauseOfDeathType.Unknown, null);
        var count = ArrestMode == "mass-casualty" ? 4 : ArrestMode == "leg" ? 2 : 1;
        var crew = Crew().Take(count).ToList();
        if (arrestMedic is null || crew.Count < count)
        {
            Say($"{ArrestMode}: INCONCLUSIVE, {crew.Count} crew members and medic {arrestMedic?.Name ?? "none"}");
            Finish();
            return;
        }
        var dry = Hull.HullList.Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Width >= 200 && h.Rect.Height >= 150 && h.WaterPercentage < 10)
            .OrderByDescending(h => Vector2.Distance(h.WorldPosition, arrestMedic.WorldPosition)).ToList();
        if (ArrestMode == "refill")
        {
            arrestPatients.Add(("fibrillation and respiratory arrest", crew[0]));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["aed"], arrestMedic.Inventory, onSpawned: aed =>
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["batterycell"], aed.OwnInventory, onSpawned: battery => battery.Condition = 0));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["bvm"], arrestMedic.Inventory, onSpawned: bvm =>
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], bvm.OwnInventory, onSpawned: tank => tank.Condition = 0));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["batterycell"], arrestMedic.WorldPosition + new Vector2(60, 0));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], arrestMedic.WorldPosition + new Vector2(100, 0));
        }
        else if (ArrestMode == "leg")
        {
            arrestPatients.Add(("torn-off leg", crew[0]));
            arrestPatients.Add(("intact leg", crew[1]));
            // Only the medic treats: the conscious patient and the non-medics would put the tourniquet on before the medic does.
            SetNtcsBotAiSetting("nonMedic", false);
            SetNtcsBotAiSetting("selfCare", false);
            for (var i = 0; i < 2; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["tourniquet"], arrestMedic.Inventory);
        }
        else if (ArrestMode == "arrest")
        {
            arrestPatients.Add(("arrest with Wait order", crew[0]));
            var order = OrderPrefab.Prefabs["wait"].CreateInstance(OrderPrefab.OrderTargetType.Entity, crew[0]).WithManualPriority(CharacterInfo.HighestManualOrderPriority);
            crew[0].SetOrder(order, isNewOrder: true, speak: false, force: true);
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["bvm"], arrestMedic.Inventory, onSpawned: bvm =>
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], bvm.OwnInventory));
            for (var i = 0; i < 2; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["antibloodloss2"], arrestMedic.Inventory);
        }
        else
        {
            string[] labels = ["arrest", "arterial cut", "respiratory arrest (empty BVM)", "drowning"];
            for (var i = 0; i < 3; i++) arrestPatients.Add((labels[i], crew[i]));
            arrestPatients.Add((labels[3], crew[3]));
            for (var i = 0; i < 3 && i < dry.Count; i++) TeleportInto(crew[i], dry[i]);
            // The drowning patient goes to the wet room (ballast, bilge) closest to the medic.
            if (Hull.HullList.Where(h => h.Submarine == Submarine.MainSub && h.IsWetRoom).MinBy(h => Vector2.Distance(h.WorldPosition, arrestMedic.WorldPosition)) is { } wet)
            {
                TeleportInto(crew[3], wet);
                floodedHull = wet;
            }
            // Limited supplies: one tourniquet with the medic; loose tanks for the empty BVM from the cabinet.
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["tourniquet"], arrestMedic.Inventory);
            for (var i = 0; i < 2; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], arrestMedic.WorldPosition + new Vector2(40 * i, 0));
        }
        Say($"{ArrestMode}: medic {arrestMedic.Name}, medical skill {arrestMedic.GetSkillLevel("medical".ToIdentifier()):0}");
        foreach (var (label, patient) in arrestPatients)
            Say($"{ArrestMode}: {label}: {patient.Name} in {patient.CurrentHull?.DisplayName}, {Vector2.Distance(patient.WorldPosition, arrestMedic.WorldPosition) / 100:0} m away");
        arrestAt = now;
    }

    private static void TeleportInto(Character c, Hull hull) => c.TeleportTo(new Vector2(hull.WorldPosition.X, hull.WorldRect.Y - hull.Rect.Height + 60));

    private void TickArrest(double now)
    {
        if (arrestAt < 0) return;
        var t = now - arrestAt;
        if (!arrestInjured && t >= 1)
        {
            arrestInjured = true;
            // Opioid overdose above 60: NT restores the respiratory arrest every cycle and knocks the patient out (without a cause, it goes away on its own).
            if (ArrestMode == "refill")
                Injure(arrestPatients[0].Patient, ("fibrillation", LimbType.Torso, 30), ("opiateoverdose", LimbType.Torso, 80), ("respiratoryarrest", LimbType.Torso, 100));
            else if (ArrestMode == "leg")
            {
                var severed = arrestPatients[0].Patient;
                Injure(severed, ("arterialcut", LimbType.LeftLeg, 100), ("bleeding", LimbType.LeftLeg, 40), ("bloodloss", LimbType.Torso, 20));
                Injure(arrestPatients[1].Patient, ("arterialcut", LimbType.RightLeg, 60), ("bleeding", LimbType.RightLeg, 30));
                // The knee is the joint the explosion cuts on a living character (NT ragdoll): the shin and foot come off together.
                var knee = severed.AnimController.LimbJoints.FirstOrDefault(j => j.LimbA.type == LimbType.LeftThigh && j.LimbB.type == LimbType.LeftLeg);
                if (knee is not null) severed.AnimController.SeverLimbJoint(knee);
                Say($"leg: knee {(severed.AnimController.GetLimb(LimbType.LeftLeg) is null ? "severed (GetLimb null)" : "NOT severed")}");
            }
            else if (ArrestMode == "arrest")
                Injure(arrestPatients[0].Patient, ("cardiacarrest", LimbType.Torso, 100), ("respiratoryarrest", LimbType.Torso, 100), ("bloodloss", LimbType.Torso, 50));
            else
            {
                Injure(arrestPatients[0].Patient, ("cardiacarrest", LimbType.Torso, 100));
                Injure(arrestPatients[1].Patient, ("arterialcut", LimbType.LeftLeg, 60), ("bleeding", LimbType.LeftLeg, 50), ("bloodloss", LimbType.Torso, 20));
                Injure(arrestPatients[2].Patient, ("opiateoverdose", LimbType.Torso, 80), ("respiratoryarrest", LimbType.Torso, 100));
                // Unconscious in a coma (above 15), no other injury: only the water kills them.
                Injure(arrestPatients[3].Patient, ("coma", LimbType.Head, 35));
            }
            Say($"{ArrestMode}: injuries applied");
            nextArrestReport = now + 2;
            return;
        }
        if (!arrestInjured) return;

        // The ballast stays full while the drowning patient is there (the pumps emptied it and the patient never drowned).
        if (floodedHull is not null && arrestPatients.Count > 3 && arrestPatients[3].Patient.CurrentHull == floodedHull) floodedHull.WaterVolume = floodedHull.Volume;
        var arrest = arrestPatients[0].Patient;
        foreach (var line in FullTrace(arrestMedic!))
        {
            if (!seenArrestTrace.Add(line)) continue;
            foreach (var (label, patient) in arrestPatients.Where(p => line.Contains(p.Patient.Name)))
            {
                if (line.Contains("assigned") || line.Contains("applied") || line.Contains("choice:") || line.Contains("loaded into") || line.Contains("removed from") || line.Contains("secure")
                    || line.Contains("nothing actionable") || line.Contains("CPR") || line.Contains("effect confirmed") || line.Contains("no evidence"))
                    Say($"{ArrestMode}: [{arrestMedic!.Name}] ({label}) {line}");
                if ((line.Contains("applied") || line.Contains("choice:") || line.Contains("secure")) && !firstCare.ContainsKey(label)) firstCare[label] = t - 1;
                // Interruption: during the arrest, a choice that neither reverses the arrest nor is a massive hemorrhage.
                if (patient == arrest && line.Contains("choice:") && Affliction(arrest, "cardiacarrest") > 0.1f
                    && !(line.Contains("cpr") || line.Contains("aed") || line.Contains("defibrillator") || line.Contains("adrenaline") || line.Contains("tourniquet")))
                    cprInterruptions++;
                if (line.Contains("loaded into") && line.Contains("(bvm)")) tankLoaded = true;
                if (line.Contains("loaded into") && (line.Contains("(aed)") || line.Contains("(defibrillator)"))) batteryLoaded = true;
                if (line.Contains("applied aed")) shocked = true;
                if (line.Contains("applied bvm")) ventilated = true;
                if (line.Contains("effect confirmed: tourniquet")) tourniquetConfirmed.Add(label);
                if (line.Contains("no evidence: tourniquet")) tourniquetUncertain[label] = tourniquetUncertain.GetValueOrDefault(label) + 1;
            }
        }

        if (now >= nextArrestReport)
        {
            nextArrestReport = now + 10;
            foreach (var (label, patient) in arrestPatients)
                Say($"{ArrestMode}: t={t - 1:0} s: {label}: {(patient.IsDead ? "DEAD" : "alive")}; " + string.Join(", ",
                    new[] { "cardiacarrest", "respiratoryarrest", "neurotrauma", "bloodloss", "hypoxemia" }.Select(id => (id, s: Affliction(patient, id))).Where(v => v.s >= 0.5f)
                        .Select(v => $"{v.id} {v.s:0}")));
        }
        var limit = ArrestMode == "mass-casualty" ? MassRunSeconds : ArrestRunSeconds;
        var done = ArrestMode == "leg" && tourniquetConfirmed.Count == arrestPatients.Count;
        if (t - 1 < limit && !done && !arrestPatients.All(p => p.Patient.IsDead)) return;

        Say($"{ArrestMode}: END at t={t - 1:0} s");
        foreach (var (label, patient) in arrestPatients)
            Say($"{ArrestMode}: outcome {label}: {(patient.IsDead ? $"DEAD ({patient.CauseOfDeath?.Type})" : "alive")}; first treatment "
                + (firstCare.TryGetValue(label, out var first) ? $"at {first:0} s" : "NONE"));
        if (ArrestMode == "arrest")
            Say($"arrest: {(firstCare.ContainsKey(arrestPatients[0].Label) ? "treated despite the Wait order" : "FAIL: ignored because of the Wait order")}; "
                + $"CPR interruptions during the arrest: {cprInterruptions} {(cprInterruptions == 0 ? "(ok)" : "(FAIL)")}");
        else if (ArrestMode == "refill")
            Say($"refill: AED battery swapped: {(batteryLoaded ? "yes" : "NO")}; shock delivered: {(shocked ? "yes" : "NO")}; "
                + $"BVM tank swapped: {(tankLoaded ? "yes" : "NO")}; ventilated: {(ventilated ? "yes" : "NO")}");
        else if (ArrestMode == "leg")
            foreach (var (label, _) in arrestPatients)
                Say($"leg: tourniquet on the {label}: {(tourniquetConfirmed.Contains(label) ? "confirmed (ok)" : "NOT confirmed (FAIL)")}; "
                    + $"attempts without evidence: {tourniquetUncertain.GetValueOrDefault(label)}");
        else
            Say($"mass-casualty: tank loaded into the BVM: {(tankLoaded ? "yes" : "NO")}; treated: {firstCare.Count}/{arrestPatients.Count}");
        Finish();
    }

    private static float Affliction(Character c, string id) => c.CharacterHealth.GetAllAfflictions(a => a.Identifier == id).Sum(a => a.Strength);
}
