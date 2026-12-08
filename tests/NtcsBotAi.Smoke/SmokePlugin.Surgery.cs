using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Modos de cirurgia (NTCSBOTAI_SMOKE=cirurgia, aguardar ou cirurgiao-caiu). Os pacientes ficam sob anestesia do NT (operáveis
/// sem choque) e os médicos recebem kit cirúrgico, suturas e implantes.
/// <list type="bullet">
/// <item><c>cirurgia</c>: fratura de crânio, sangramento interno e corte arterial com torniquete; no fim, tudo curado e fechado.</item>
/// <item><c>aguardar</c>: tripulante com a ordem Aguardar e sangrando; nenhum outro bot é atribuído a ele em 40 s.</item>
/// <item><c>cirurgiao-caiu</c>: o cirurgião morre depois da incisão; outro retoma ou fecha, e nada fica aberto.</item>
/// <item><c>gangrena</c>: perna necrosada (gangrena 60); amputada e fechada.</item>
/// <item><c>saque</c>: como <c>cirurgiao-caiu</c>, mas o único material de cirurgia do submarino fica no corpo do cirurgião morto;
/// o próximo pega dele e termina ou fecha.</item>
/// </list>
/// </summary>
public sealed partial class SmokePlugin
{
    private const double SurgerySeconds = 240;
    private const double WaitOrderSeconds = 40;
    private const double FallenSeconds = 150;
    private const float Anesthesia = 30;

    private static readonly string? SurgeryMode =
        Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") is var mode && mode is "cirurgia" or "aguardar" or "cirurgiao-caiu" or "gangrena" or "saque" ? mode : null;

    private static readonly string[] SurgicalStages = ["surgeryincision", "clampedbleeding", "retractedskin", "drilledbones", "sawedbones"];

    private static readonly string[] SurgicalSupplies = ["surgerykit", "suture", "osteosynthesisimplants"];

    private static bool Fallen => SurgeryMode is "cirurgiao-caiu" or "saque";

    /// <summary>Modo saque: o material que estava com o cirurgião morto, para ver com quem terminou.</summary>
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
        var count = SurgeryMode == "cirurgia" ? 3 : 1;
        var crew = Crew().Take(count).ToList();
        if (crew.Count < count || SurgeryMode != "aguardar" && medics.Count == 0)
        {
            Say($"cirurgia: INCONCLUSIVO, {crew.Count} tripulantes e {medics.Count} médicos");
            Finish();
            return;
        }
        if (SurgeryMode != "aguardar")
            foreach (var medic in medics) GiveSurgeryKit(medic);
        var anchor = medics.FirstOrDefault() ?? Bots().First(b => !crew.Contains(b));
        var hull = Hull.HullList
            .Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Width >= 300 && h.Rect.Height >= 150 && h.WaterPercentage < 10)
            .MaxBy(h => Vector2.Distance(h.WorldPosition, anchor.WorldPosition));
        string[] labels = SurgeryMode switch
        {
            "cirurgia" => ["crânio", "sangramento interno", "artéria"],
            "aguardar" => ["aguardar"],
            "gangrena" => ["gangrena"],
            _ => ["crânio"],
        };
        for (var i = 0; i < count; i++)
        {
            if (hull is not null) crew[i].TeleportTo(new Vector2(hull.WorldPosition.X + (i - 1) * 80, hull.WorldRect.Y - hull.Rect.Height + 60));
            surgeryPatients.Add((labels[i], crew[i]));
        }
        Say($"cirurgia: modo {SurgeryMode}; médicos {string.Join(", ", medics.Select(m => $"{m.Name} (medicina {m.GetSkillLevel("medical".ToIdentifier()):0})"))}; pacientes em {hull?.DisplayName}");
        surgeryAt = now;
        nextSurgeryReport = now + 10;
    }

    private void TickSurgery(double now)
    {
        if (surgeryAt < 0) return;
        var t = now - surgeryAt;
        if (SurgeryMode == "saque" && deadSurgeon is not null && now >= nextLootProbe) ProbeLoot(now);
        // Fere um segundo depois do teleporte, já no compartimento novo.
        if (!surgeryInjured && t >= 1)
        {
            surgeryInjured = true;
            foreach (var (label, patient) in surgeryPatients) Say($"cirurgia: {label}: {Injure(label, patient)}");
        }
        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var (label, patient) in surgeryPatients)
                foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name)))
                    // No saque, o rastro inteiro do cirurgião: a busca do material no corpo é o que se quer ver.
                    if ((Fallen || line.Contains("cirurgia") || line.Contains("atribuído") || line.Contains("operar") || line.Contains("escolha:") || line.Contains("aplicou")
                            || line.Contains("veto") || line.Contains("nada acionável")) && seenSurgeryTrace.Add($"{bot.ID}|{line}"))
                        Say($"cirurgia: [{bot.Name}] {line}");
        if (SurgeryMode == "aguardar") TrackWaitOrder();
        if (Fallen && surgeonKilledAt < 0) KillSurgeonAfterIncision(now);
        if (now >= nextSurgeryReport)
        {
            nextSurgeryReport = now + 10;
            foreach (var (label, patient) in surgeryPatients) Say($"cirurgia: t={t:0} s: {label}: {SurgeryState(patient)}");
        }

        var limit = SurgeryMode switch { "aguardar" => WaitOrderSeconds, "cirurgiao-caiu" or "saque" => FallenSeconds, _ => SurgerySeconds };
        var settled = SurgeryMode is "cirurgia" or "gangrena" && surgeryInjured && t > 20 && surgeryPatients.All(p => Cured(p.Label, p.Patient) && OpenStages(p.Patient).Count == 0);
        var fallenSettled = Fallen && surgeonKilledAt >= 0 && now - surgeonKilledAt > 20 && OpenStages(surgeryPatients[0].Patient).Count == 0;
        if (t < limit && !settled && !fallenSettled && surgeryPatients.All(p => !p.Patient.IsDead)) return;
        foreach (var (label, patient) in surgeryPatients)
        {
            Say($"cirurgia: FIM {label}: {SurgeryState(patient)}; curado {Cured(label, patient)}; etapas abertas {OpenStages(patient).Count}");
            foreach (var line in NtcsBotAi("PatientLines", patient.Name)) Say($"cirurgia: {label}: {line}");
        }
        if (SurgeryMode == "aguardar")
            Say($"cirurgia: FIM aguardar: outros bots atribuídos ao paciente: {(waitIntruders.Count == 0 ? "nenhum" : string.Join(", ", waitIntruders))}");
        if (Fallen)
            Say($"cirurgia: FIM cirurgião caído: {(surgeonKilledAt < 0 ? "a incisão não aconteceu" : $"morto {surgeonKilledAt - surgeryAt:0} s depois do início")}");
        if (SurgeryMode == "saque")
            Say($"cirurgia: FIM saque: material do corpo: {string.Join(", ", lootIds.Select(id => Entity.FindEntityByID(id) is Item { Removed: false } it
                ? $"{it.Name} com {(it.GetRootInventoryOwner() as Character)?.Name ?? "ninguém"}" : $"#{id} usado"))}");
        Finish();
    }

    private string Injure(string label, Character patient)
    {
        Apply(patient, LimbType.Torso, "anesthesia", Anesthesia);
        switch (label)
        {
            case "crânio":
                Apply(patient, LimbType.Head, "fracturedskull", 100);
                break;
            case "sangramento interno":
                Apply(patient, LimbType.Torso, "internalbleeding", 50);
                break;
            case "gangrena":
                Apply(patient, LimbType.LeftLeg, "gangrene", 60);
                break;
            case "artéria":
                Apply(patient, LimbType.RightLeg, "arterialcut", 60);
                Apply(patient, LimbType.RightLeg, "tourniqueted", 100);
                break;
            case "aguardar":
                // Sem anestesia: um ferido comum, só que com a ordem Aguardar.
                patient.CharacterHealth.ReduceAllAfflictionsOnAllLimbs(1000);
                Apply(patient, LimbType.LeftArm, "bleeding", 30);
                var order = OrderPrefab.Prefabs["wait"].CreateInstance(OrderPrefab.OrderTargetType.Entity, patient).WithManualPriority(CharacterInfo.HighestManualOrderPriority);
                patient.SetOrder(order, isNewOrder: true, speak: false, force: true);
                return $"{patient.Name} sangrando com a ordem Aguardar ({string.Join(", ", patient.CurrentOrders.Select(o => o.Identifier))})";
        }
        return $"{patient.Name} sob anestesia {Anesthesia}";
    }

    /// <summary>Qualquer bot além do próprio paciente atribuído a ele, pelo rastro do despacho.</summary>
    private void TrackWaitOrder()
    {
        var patient = surgeryPatients[0].Patient;
        foreach (var bot in Bots().Where(b => b != patient))
            if (FullTrace(bot).Any(l => l.Contains(patient.Name) && l.Contains("atribuído pelo despacho")) && waitIntruders.Add(bot.ID))
                Say($"cirurgia: aguardar: {bot.Name} foi atribuído ao paciente com Aguardar");
    }

    /// <summary>Mata quem fez a incisão no paciente, logo depois dela.</summary>
    private void KillSurgeonAfterIncision(double now)
    {
        var patient = surgeryPatients[0].Patient;
        if (!OpenStages(patient).Any(s => s.StartsWith("surgeryincision", StringComparison.Ordinal))) return;
        var surgeon = Bots().FirstOrDefault(b => FullTrace(b).Any(l => l.Contains(patient.Name) && l.Contains("cirurgia: incise")));
        if (surgeon is null) return;
        surgeon.Kill(CauseOfDeathType.Unknown, null);
        surgeonKilledAt = now;
        deadSurgeon = surgeon;
        Say($"cirurgia: cirurgião {surgeon.Name} morto depois da incisão; etapas abertas: {string.Join(", ", OpenStages(patient))}");
        if (SurgeryMode != "saque") return;
        // Só o corpo fica com material: o dos outros médicos e o dos armários sai do jogo.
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
        Say($"cirurgia: saque: {removed} itens de cirurgia retirados; no corpo de {surgeon.Name}: {lootIds.Count}");
    }

    /// <summary>
    /// Diagnóstico do saque: para cada médico vivo, as condições que o jogo exige para pegar um item do inventário do corpo
    /// (Character.CanInteractWith(Item) → CanAccessInventory → IsInventoryAccessibleTo e CanInteractWith(corpo)).
    /// </summary>
    private void ProbeLoot(double now)
    {
        nextLootProbe = now + 5;
        var corpse = deadSurgeon!;
        var loot = lootIds.Select(id => Entity.FindEntityByID(id)).OfType<Item>().FirstOrDefault(i => !i.Removed && i.GetRootInventoryOwner() == corpse);
        if (loot is null) return;
        foreach (var medic in Bots().Where(IsMedic))
            Say($"cirurgia: sonda: {medic.Name} a {Vector2.Distance(medic.WorldPosition, corpse.WorldPosition) / 100:0.0} m do corpo; item {loot.Name} "
                + $"(oculto {loot.IsHidden}, interagível {loot.IsInteractable(medic)}); inventário travado {corpse.Inventory.Locked}; "
                + $"acessível {corpse.IsInventoryAccessibleTo(medic)}; corpo selecionável {corpse.CanBeSelected}; "
                + $"interage com o corpo {medic.CanInteractWith(corpse)}; interage com o item {medic.CanInteractWith(loot)}; pode interagir {medic.CanInteract}");
    }

    private static bool Cured(string label, Character patient) => label switch
    {
        "crânio" => Strength(patient, "fracturedskull") <= 0,
        "sangramento interno" => Strength(patient, "internalbleeding") < 20,
        "artéria" => Strength(patient, "arterialcut") <= 0 && Strength(patient, "tourniqueted") <= 0,
        "gangrena" => Strength(patient, "amputation_nt") > 0 && Strength(patient, "gangrene") < 50,
        _ => true,
    };

    private static string SurgeryState(Character patient) =>
        $"{patient.Name} {(patient.IsDead ? "MORTO" : "vivo")}, consciente {!patient.IsUnconscious}, crânio {Strength(patient, "fracturedskull"):0}, "
        + $"sangramento interno {Strength(patient, "internalbleeding"):0}, artéria {Strength(patient, "arterialcut"):0}, torniquete {Strength(patient, "tourniqueted"):0}, "
        + $"gangrena {Strength(patient, "gangrene"):0}, amputado {Strength(patient, "amputation_nt") > 0}, "
        + $"anestesia {Strength(patient, "anesthesia"):0}, choque {Strength(patient, "traumaticshock"):0}, perda de sangue {Strength(patient, "bloodloss"):0}; "
        + $"etapas [{string.Join(", ", OpenStages(patient))}]";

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

    private void GiveSurgeryKit(Character medic)
    {
        foreach (var id in new[] { "surgerykit", "suture", "suture", "suture", "osteosynthesisimplants" })
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs[id], medic.Inventory);
    }
}
