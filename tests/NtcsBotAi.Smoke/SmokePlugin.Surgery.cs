using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Surgery modes (NTCSBOTAI_SMOKE=surgery, wait-order or surgeon-down). The patients are under NT anesthesia (operable
/// without shock) and the medics receive a surgical kit, sutures and implants.
/// <list type="bullet">
/// <item><c>surgery</c>: skull fracture, internal bleeding and an arterial cut with a tourniquet; in the end, everything cured and closed.</item>
/// <item><c>wait-order</c>: crew member with the Wait order and bleeding; no other bot is assigned to them within 40 s.</item>
/// <item><c>surgeon-down</c>: the surgeon dies after the incision; another resumes or closes, and nothing is left open.</item>
/// <item><c>gangrene</c>: necrotic leg (gangrene 60); amputated and closed.</item>
/// <item><c>loot</c>: like <c>surgeon-down</c>, but the only surgical material in the submarine is on the dead surgeon's body;
/// the next one takes it from there and finishes or closes.</item>
/// </list>
/// </summary>
public sealed partial class SmokePlugin
{
    private const double SurgerySeconds = 240;
    private const double WaitOrderSeconds = 40;
    private const double FallenSeconds = 150;
    private const float Anesthesia = 30;

    private static readonly string? SurgeryMode =
        Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") is var mode && mode is "surgery" or "surgery-fetch" or "wait-order" or "surgeon-down" or "gangrene" or "loot" ? mode : null;

    private static readonly string[] SurgicalStages = ["surgeryincision", "clampedbleeding", "retractedskin", "drilledbones", "sawedbones"];

    private static readonly string[] SurgicalSupplies = ["surgerykit", "suture", "osteosynthesisimplants"];

    private static bool Fallen => SurgeryMode is "surgeon-down" or "loot";

    /// <summary>Loot mode: the material that was with the dead surgeon, to see who ended up with it.</summary>
    private readonly List<ushort> lootIds = [];
    private Character? deadSurgeon;
    private double nextLootProbe;

    private readonly List<(string Label, Character Patient)> surgeryPatients = [];
    private readonly HashSet<string> seenSurgeryTrace = [];
    private double surgeryAt = -1;
    private double nextSurgeryReport;
    private bool surgeryInjured;
    private double surgeonKilledAt = -1;
    private readonly HashSet<int> waitIntruders = [];

    private void StartSurgery(double now)
    {
        var medics = Bots().Where(IsMedic).ToList();
        var count = SurgeryMode == "surgery" ? 3 : 1;
        var crew = Crew().Take(count).ToList();
        if (crew.Count < count || SurgeryMode != "wait-order" && medics.Count == 0)
        {
            Say($"surgery: INCONCLUSIVE, {crew.Count} crew members and {medics.Count} medics");
            Finish();
            return;
        }
        if (SurgeryMode != "wait-order")
            foreach (var medic in medics) GiveSurgeryKit(medic, withSutures: SurgeryMode != "surgery-fetch");
        // surgery-fetch: the sutures lie where the surgeon starts, the patient goes to the farthest room, so the supply fetch walks
        // away from the patient and back (release review: the surgeon used to turn back at the cabinet forever).
        if (SurgeryMode == "surgery-fetch" && medics.FirstOrDefault() is { } fetcher)
            for (var i = 0; i < 3; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["suture"], fetcher.WorldPosition + new Vector2(40 * i, 0));
        var anchor = medics.FirstOrDefault() ?? Bots().First(b => !crew.Contains(b));
        var hull = Hull.HullList
            .Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Width >= 300 && h.Rect.Height >= 150 && h.WaterPercentage < 10)
            .MaxBy(h => Vector2.Distance(h.WorldPosition, anchor.WorldPosition));
        string[] labels = SurgeryMode switch
        {
            "surgery" => ["skull", "internal bleeding", "artery"],
            "wait-order" => ["wait-order"],
            "gangrene" => ["gangrene"],
            _ => ["skull"],
        };
        for (var i = 0; i < count; i++)
        {
            if (hull is not null) crew[i].TeleportTo(new Vector2(hull.WorldPosition.X + (i - 1) * 80, hull.WorldRect.Y - hull.Rect.Height + 60));
            surgeryPatients.Add((labels[i], crew[i]));
        }
        Say($"surgery: mode {SurgeryMode}; medics {string.Join(", ", medics.Select(m => $"{m.Name} (medical skill {m.GetSkillLevel("medical".ToIdentifier()):0})"))}; patients in {hull?.DisplayName}");
        surgeryAt = now;
        nextSurgeryReport = now + 10;
    }

    private void TickSurgery(double now)
    {
        if (surgeryAt < 0) return;
        var t = now - surgeryAt;
        if (SurgeryMode == "loot" && deadSurgeon is not null && now >= nextLootProbe) ProbeLoot(now);
        // Injures one second after the teleport, already in the new hull.
        if (!surgeryInjured && t >= 1)
        {
            surgeryInjured = true;
            foreach (var (label, patient) in surgeryPatients) Say($"surgery: {label}: {Injure(label, patient)}");
        }
        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var (label, patient) in surgeryPatients)
                foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name)))
                    // In loot mode, the surgeon's whole trace: the fetch of the material from the body is what we want to see.
                    if ((Fallen || line.Contains("surgery") || line.Contains("assigned") || line.Contains("operate") || line.Contains("choice:") || line.Contains("applied")
                            || line.Contains("veto") || line.Contains("nothing actionable")) && seenSurgeryTrace.Add($"{bot.ID}|{line}"))
                        Say($"surgery: [{bot.Name}] {line}");
        if (SurgeryMode == "wait-order") TrackWaitOrder();
        if (Fallen && surgeonKilledAt < 0) KillSurgeonAfterIncision(now);
        if (now >= nextSurgeryReport)
        {
            nextSurgeryReport = now + 10;
            foreach (var (label, patient) in surgeryPatients) Say($"surgery: t={t:0} s: {label}: {SurgeryState(patient)}");
        }

        var limit = SurgeryMode switch { "wait-order" => WaitOrderSeconds, "surgeon-down" or "loot" => FallenSeconds, _ => SurgerySeconds };
        var settled = SurgeryMode is "surgery" or "gangrene" && surgeryInjured && t > 20 && surgeryPatients.All(p => Cured(p.Label, p.Patient) && OpenStages(p.Patient).Count == 0);
        var fallenSettled = Fallen && surgeonKilledAt >= 0 && now - surgeonKilledAt > 20 && OpenStages(surgeryPatients[0].Patient).Count == 0;
        if (t < limit && !settled && !fallenSettled && surgeryPatients.All(p => !p.Patient.IsDead)) return;
        foreach (var (label, patient) in surgeryPatients)
        {
            Say($"surgery: END {label}: {SurgeryState(patient)}; cured {Cured(label, patient)}; open stages {OpenStages(patient).Count}");
            foreach (var line in NtcsBotAi("PatientLines", patient.Name)) Say($"surgery: {label}: {line}");
        }
        if (SurgeryMode == "wait-order")
            Say($"surgery: END wait-order: other bots assigned to the patient: {(waitIntruders.Count == 0 ? "none" : string.Join(", ", waitIntruders))}");
        if (Fallen)
            Say($"surgery: END surgeon down: {(surgeonKilledAt < 0 ? "the incision did not happen" : $"killed {surgeonKilledAt - surgeryAt:0} s after the start")}");
        if (SurgeryMode == "loot")
            Say($"surgery: END loot: material from the body: {string.Join(", ", lootIds.Select(id => Entity.FindEntityByID(id) is Item { Removed: false } it
                ? $"{it.Name} with {(it.GetRootInventoryOwner() as Character)?.Name ?? "nobody"}" : $"#{id} used"))}");
        Finish();
    }

    private string Injure(string label, Character patient)
    {
        Apply(patient, LimbType.Torso, "anesthesia", Anesthesia);
        switch (label)
        {
            case "skull":
                Apply(patient, LimbType.Head, "fracturedskull", 100);
                break;
            case "internal bleeding":
                Apply(patient, LimbType.Torso, "internalbleeding", 50);
                break;
            case "gangrene":
                Apply(patient, LimbType.LeftLeg, "gangrene", 60);
                break;
            case "artery":
                Apply(patient, LimbType.RightLeg, "arterialcut", 60);
                Apply(patient, LimbType.RightLeg, "tourniqueted", 100);
                break;
            case "wait-order":
                // No anesthesia: an ordinary wounded patient, except with the Wait order.
                patient.CharacterHealth.ReduceAllAfflictionsOnAllLimbs(1000);
                Apply(patient, LimbType.LeftArm, "bleeding", 30);
                var order = OrderPrefab.Prefabs["wait"].CreateInstance(OrderPrefab.OrderTargetType.Entity, patient).WithManualPriority(CharacterInfo.HighestManualOrderPriority);
                patient.SetOrder(order, isNewOrder: true, speak: false, force: true);
                return $"{patient.Name} bleeding with the Wait order ({string.Join(", ", patient.CurrentOrders.Select(o => o.Identifier))})";
        }
        return $"{patient.Name} under anesthesia {Anesthesia}";
    }

    /// <summary>Any bot other than the patient themselves assigned to them, by the dispatch trace.</summary>
    private void TrackWaitOrder()
    {
        var patient = surgeryPatients[0].Patient;
        foreach (var bot in Bots().Where(b => b != patient))
            if (FullTrace(bot).Any(l => l.Contains(patient.Name) && l.Contains("assigned by dispatch")) && waitIntruders.Add(bot.ID))
                Say($"surgery: wait-order: {bot.Name} was assigned to the patient with the Wait order");
    }

    /// <summary>Kills whoever made the incision on the patient, right after it.</summary>
    private void KillSurgeonAfterIncision(double now)
    {
        var patient = surgeryPatients[0].Patient;
        if (!OpenStages(patient).Any(s => s.StartsWith("surgeryincision", StringComparison.Ordinal))) return;
        var surgeon = Bots().FirstOrDefault(b => FullTrace(b).Any(l => l.Contains(patient.Name) && l.Contains("surgery: incise")));
        if (surgeon is null) return;
        surgeon.Kill(CauseOfDeathType.Unknown, null);
        surgeonKilledAt = now;
        deadSurgeon = surgeon;
        Say($"surgery: surgeon {surgeon.Name} killed after the incision; open stages: {string.Join(", ", OpenStages(patient))}");
        if (SurgeryMode != "loot") return;
        // Only the body keeps material: that of the other medics and of the cabinets is removed from the game.
        var removed = 0;
        foreach (var item in Item.ItemList.Where(i => SurgicalSupplies.Contains(i.Prefab.Identifier.Value)).ToList())
        {
            if (item.GetRootInventoryOwner() == surgeon) lootIds.Add(item.ID);
            else
            {
                Entity.Spawner.AddItemToRemoveQueue(item);
                removed++;
            }
        }
        Say($"surgery: loot: {removed} surgery items removed; on the body of {surgeon.Name}: {lootIds.Count}");
    }

    /// <summary>
    /// Loot diagnostic: for each living medic, the conditions the game requires to take an item from the body's inventory
    /// (Character.CanInteractWith(Item) → CanAccessInventory → IsInventoryAccessibleTo and CanInteractWith(corpse)).
    /// </summary>
    private void ProbeLoot(double now)
    {
        nextLootProbe = now + 5;
        var corpse = deadSurgeon!;
        var loot = lootIds.Select(id => Entity.FindEntityByID(id)).OfType<Item>().FirstOrDefault(i => !i.Removed && i.GetRootInventoryOwner() == corpse);
        if (loot is null) return;
        foreach (var medic in Bots().Where(IsMedic))
            Say($"surgery: probe: {medic.Name} {Vector2.Distance(medic.WorldPosition, corpse.WorldPosition) / 100:0.0} m from the corpse; item {loot.Name} "
                + $"(hidden {loot.IsHidden}, interactable {loot.IsInteractable(medic)}); inventory locked {corpse.Inventory.Locked}; "
                + $"accessible {corpse.IsInventoryAccessibleTo(medic)}; corpse selectable {corpse.CanBeSelected}; "
                + $"can interact with the corpse {medic.CanInteractWith(corpse)}; can interact with the item {medic.CanInteractWith(loot)}; can interact {medic.CanInteract}");
    }

    private static bool Cured(string label, Character patient) => label switch
    {
        "skull" => Strength(patient, "fracturedskull") <= 0,
        "internal bleeding" => Strength(patient, "internalbleeding") < 20,
        "artery" => Strength(patient, "arterialcut") <= 0 && Strength(patient, "tourniqueted") <= 0,
        "gangrene" => Strength(patient, "amputation_nt") > 0 && Strength(patient, "gangrene") < 50,
        _ => true,
    };

    private static string SurgeryState(Character patient) =>
        $"{patient.Name} {(patient.IsDead ? "DEAD" : "alive")}, conscious {!patient.IsUnconscious}, skull {Strength(patient, "fracturedskull"):0}, "
        + $"internal bleeding {Strength(patient, "internalbleeding"):0}, artery {Strength(patient, "arterialcut"):0}, tourniquet {Strength(patient, "tourniqueted"):0}, "
        + $"gangrene {Strength(patient, "gangrene"):0}, amputated {Strength(patient, "amputation_nt") > 0}, "
        + $"anesthesia {Strength(patient, "anesthesia"):0}, shock {Strength(patient, "traumaticshock"):0}, blood loss {Strength(patient, "bloodloss"):0}; "
        + $"stages [{string.Join(", ", OpenStages(patient))}]";

    private static List<string> OpenStages(Character patient) =>
        patient.CharacterHealth.GetAllAfflictions(a => SurgicalStages.Contains(a.Identifier.Value) && a.Strength > 0)
            .Select(a => $"{a.Identifier} {a.Strength:0} ({patient.CharacterHealth.GetAfflictionLimb(a)?.type})").ToList();

    private static float Strength(Character patient, string id) =>
        patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == id).Sum(a => a.Strength);

    private static void Apply(Character patient, LimbType limb, string id, float strength)
    {
        if (patient.AnimController.GetLimb(limb) is { } target && AfflictionPrefab.Prefabs.TryGet(id.ToIdentifier(), out var prefab))
            patient.CharacterHealth.ApplyAffliction(target, prefab.Instantiate(strength));
    }

    private void GiveSurgeryKit(Character medic, bool withSutures)
    {
        foreach (var id in withSutures ? new[] { "surgerykit", "suture", "suture", "suture", "osteosynthesisimplants" } : ["surgerykit", "osteosynthesisimplants"])
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs[id], medic.Inventory);
    }
}
