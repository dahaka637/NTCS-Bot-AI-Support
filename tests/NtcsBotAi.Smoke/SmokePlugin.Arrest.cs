using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Relatos do usuário e revisão (ADR-0020). Um médico só, os outros médicos mortos.
/// <list type="bullet">
/// <item><c>NTCSBOTAI_SMOKE=parada</c>: a paciente tem a ordem Aguardar e entra em parada cardíaca e respiratória com perda de sangue.
/// O médico tem Ambu carregado e sangue O− à mão. Espera-se atendimento apesar da ordem e RCP sem interrupção por ventilação ou
/// transfusão enquanto durar a parada.</item>
/// <item><c>NTCSBOTAI_SMOKE=massa</c>: quatro feridos em compartimentos diferentes (parada; corte arterial; parada respiratória mantida por
/// overdose, com o Ambu vazio do armário e tanques soltos; um em coma num compartimento alagado). Mede o primeiro atendimento de cada um, se
/// o tanque foi posto no Ambu e quem sobrevive.</item>
/// <item><c>NTCSBOTAI_SMOKE=recarga</c>: fibrilação e parada respiratória; o médico tem um AED de bateria zerada e um Ambu de tanque
/// vazio, com uma bateria e um tanque soltos perto. Espera-se a troca dos dois e o choque e a ventilação com o conteúdo novo.</item>
/// <item><c>NTCSBOTAI_SMOKE=perna</c>: corte arterial em duas pernas, uma arrancada abaixo do joelho (como a granada faz) e outra inteira.
/// Espera-se o torniquete confirmado nas duas (relato do usuário: na perna arrancada, o NT recebia membro nulo e o bot repetia a cada 30 s).</item>
/// </list>
/// </summary>
public sealed partial class SmokePlugin
{
    private const double ArrestRunSeconds = 120;
    private const double MassRunSeconds = 180;

    private static readonly string? ArrestMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") is var mode && mode is "parada" or "massa" or "recarga" or "perna" ? mode : null;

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
        var count = ArrestMode == "massa" ? 4 : ArrestMode == "perna" ? 2 : 1;
        var crew = Crew().Take(count).ToList();
        if (arrestMedic is null || crew.Count < count)
        {
            Say($"{ArrestMode}: INCONCLUSIVO, {crew.Count} tripulantes e médico {arrestMedic?.Name ?? "nenhum"}");
            Finish();
            return;
        }
        var dry = Hull.HullList.Where(h => h.Submarine == Submarine.MainSub && !h.IsWetRoom && h.Rect.Width >= 200 && h.Rect.Height >= 150 && h.WaterPercentage < 10)
            .OrderByDescending(h => Vector2.Distance(h.WorldPosition, arrestMedic.WorldPosition)).ToList();
        if (ArrestMode == "recarga")
        {
            arrestPatients.Add(("fibrilação e parada respiratória", crew[0]));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["aed"], arrestMedic.Inventory, onSpawned: aed =>
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["batterycell"], aed.OwnInventory, onSpawned: battery => battery.Condition = 0));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["bvm"], arrestMedic.Inventory, onSpawned: bvm =>
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], bvm.OwnInventory, onSpawned: tank => tank.Condition = 0));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["batterycell"], arrestMedic.WorldPosition + new Vector2(60, 0));
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], arrestMedic.WorldPosition + new Vector2(100, 0));
        }
        else if (ArrestMode == "perna")
        {
            arrestPatients.Add(("perna arrancada", crew[0]));
            arrestPatients.Add(("perna inteira", crew[1]));
            // Só o médico trata: o paciente consciente e os não-médicos poriam o torniquete antes dele (primeira rodada).
            SetNtcsBotAiSetting("nonMedic", false);
            SetNtcsBotAiSetting("selfCare", false);
            for (var i = 0; i < 2; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["tourniquet"], arrestMedic.Inventory);
        }
        else if (ArrestMode == "parada")
        {
            arrestPatients.Add(("parada com Aguardar", crew[0]));
            var order = OrderPrefab.Prefabs["wait"].CreateInstance(OrderPrefab.OrderTargetType.Entity, crew[0]).WithManualPriority(CharacterInfo.HighestManualOrderPriority);
            crew[0].SetOrder(order, isNewOrder: true, speak: false, force: true);
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["bvm"], arrestMedic.Inventory, onSpawned: bvm =>
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], bvm.OwnInventory));
            for (var i = 0; i < 2; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["antibloodloss2"], arrestMedic.Inventory);
        }
        else
        {
            string[] labels = ["parada", "corte arterial", "parada respiratória (Ambu vazio)", "afogando"];
            for (var i = 0; i < 3; i++) arrestPatients.Add((labels[i], crew[i]));
            arrestPatients.Add((labels[3], crew[3]));
            for (var i = 0; i < 3 && i < dry.Count; i++) TeleportInto(crew[i], dry[i]);
            // O afogando vai para o compartimento molhado (lastro, porão) mais próximo do médico.
            if (Hull.HullList.Where(h => h.Submarine == Submarine.MainSub && h.IsWetRoom).MinBy(h => Vector2.Distance(h.WorldPosition, arrestMedic.WorldPosition)) is { } wet)
            {
                TeleportInto(crew[3], wet);
                floodedHull = wet;
            }
            // Material limitado: um torniquete com o médico; tanques soltos para o Ambu vazio do armário.
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["tourniquet"], arrestMedic.Inventory);
            for (var i = 0; i < 2; i++) Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], arrestMedic.WorldPosition + new Vector2(40 * i, 0));
        }
        Say($"{ArrestMode}: médico {arrestMedic.Name}, medicina {arrestMedic.GetSkillLevel("medical".ToIdentifier()):0}");
        foreach (var (label, patient) in arrestPatients)
            Say($"{ArrestMode}: {label}: {patient.Name} em {patient.CurrentHull?.DisplayName}, a {Vector2.Distance(patient.WorldPosition, arrestMedic.WorldPosition) / 100:0} m");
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
            // Overdose de opioide acima de 60: o NT repõe a parada respiratória a cada ciclo e desacorda (sem causa, ela some sozinha).
            if (ArrestMode == "recarga")
                Injure(arrestPatients[0].Patient, ("fibrillation", LimbType.Torso, 30), ("opiateoverdose", LimbType.Torso, 80), ("respiratoryarrest", LimbType.Torso, 100));
            else if (ArrestMode == "perna")
            {
                var severed = arrestPatients[0].Patient;
                Injure(severed, ("arterialcut", LimbType.LeftLeg, 100), ("bleeding", LimbType.LeftLeg, 40), ("bloodloss", LimbType.Torso, 20));
                Injure(arrestPatients[1].Patient, ("arterialcut", LimbType.RightLeg, 60), ("bleeding", LimbType.RightLeg, 30));
                // O joelho é a junta que a explosão corta com o personagem vivo (ragdoll do NT): a canela e o pé saem juntos.
                var knee = severed.AnimController.LimbJoints.FirstOrDefault(j => j.LimbA.type == LimbType.LeftThigh && j.LimbB.type == LimbType.LeftLeg);
                if (knee is not null) severed.AnimController.SeverLimbJoint(knee);
                Say($"perna: joelho {(severed.AnimController.GetLimb(LimbType.LeftLeg) is null ? "cortado (GetLimb nulo)" : "NÃO cortado")}");
            }
            else if (ArrestMode == "parada")
                Injure(arrestPatients[0].Patient, ("cardiacarrest", LimbType.Torso, 100), ("respiratoryarrest", LimbType.Torso, 100), ("bloodloss", LimbType.Torso, 50));
            else
            {
                Injure(arrestPatients[0].Patient, ("cardiacarrest", LimbType.Torso, 100));
                Injure(arrestPatients[1].Patient, ("arterialcut", LimbType.LeftLeg, 60), ("bleeding", LimbType.LeftLeg, 50), ("bloodloss", LimbType.Torso, 20));
                Injure(arrestPatients[2].Patient, ("opiateoverdose", LimbType.Torso, 80), ("respiratoryarrest", LimbType.Torso, 100));
                // Desacordado em coma (acima de 15), sem outro ferimento: só a água o mata.
                Injure(arrestPatients[3].Patient, ("coma", LimbType.Head, 35));
            }
            Say($"{ArrestMode}: ferimentos aplicados");
            nextArrestReport = now + 2;
            return;
        }
        if (!arrestInjured) return;

        // O lastro fica cheio enquanto o afogando estiver lá (as bombas o esvaziavam e ele nunca chegava a se afogar).
        if (floodedHull is not null && arrestPatients.Count > 3 && arrestPatients[3].Patient.CurrentHull == floodedHull) floodedHull.WaterVolume = floodedHull.Volume;
        var arrest = arrestPatients[0].Patient;
        foreach (var line in FullTrace(arrestMedic!))
        {
            if (!seenArrestTrace.Add(line)) continue;
            foreach (var (label, patient) in arrestPatients.Where(p => line.Contains(p.Patient.Name)))
            {
                if (line.Contains("atribuído") || line.Contains("aplicou") || line.Contains("escolha:") || line.Contains("posto em") || line.Contains("tirado de") || line.Contains("assegurar")
                    || line.Contains("nada acionável") || line.Contains("RCP") || line.Contains("efeito confirmado") || line.Contains("sem evidência"))
                    Say($"{ArrestMode}: [{arrestMedic!.Name}] ({label}) {line}");
                if ((line.Contains("aplicou") || line.Contains("escolha:") || line.Contains("assegurar")) && !firstCare.ContainsKey(label)) firstCare[label] = t - 1;
                // Interrupção: durante a parada, uma escolha que não reverte a parada nem é hemorragia maciça.
                if (patient == arrest && line.Contains("escolha:") && Affliction(arrest, "cardiacarrest") > 0.1f
                    && !(line.Contains("cpr") || line.Contains("aed") || line.Contains("defibrillator") || line.Contains("adrenaline") || line.Contains("tourniquet")))
                    cprInterruptions++;
                if (line.Contains("posto em") && line.Contains("(bvm)")) tankLoaded = true;
                if (line.Contains("posto em") && (line.Contains("(aed)") || line.Contains("(defibrillator)"))) batteryLoaded = true;
                if (line.Contains("aplicou aed")) shocked = true;
                if (line.Contains("aplicou bvm")) ventilated = true;
                if (line.Contains("efeito confirmado: tourniquet")) tourniquetConfirmed.Add(label);
                if (line.Contains("sem evidência: tourniquet")) tourniquetUncertain[label] = tourniquetUncertain.GetValueOrDefault(label) + 1;
            }
        }

        if (now >= nextArrestReport)
        {
            nextArrestReport = now + 10;
            foreach (var (label, patient) in arrestPatients)
                Say($"{ArrestMode}: t={t - 1:0} s: {label}: {(patient.IsDead ? "MORTO" : "vivo")}; " + string.Join(", ",
                    new[] { "cardiacarrest", "respiratoryarrest", "neurotrauma", "bloodloss", "hypoxemia" }.Select(id => (id, s: Affliction(patient, id))).Where(v => v.s >= 0.5f)
                        .Select(v => $"{v.id} {v.s:0}")));
        }
        var limit = ArrestMode == "massa" ? MassRunSeconds : ArrestRunSeconds;
        var done = ArrestMode == "perna" && tourniquetConfirmed.Count == arrestPatients.Count;
        if (t - 1 < limit && !done && !arrestPatients.All(p => p.Patient.IsDead)) return;

        Say($"{ArrestMode}: FIM em t={t - 1:0} s");
        foreach (var (label, patient) in arrestPatients)
            Say($"{ArrestMode}: desfecho {label}: {(patient.IsDead ? $"MORTO ({patient.CauseOfDeath?.Type})" : "vivo")}; primeiro atendimento "
                + (firstCare.TryGetValue(label, out var first) ? $"em {first:0} s" : "NENHUM"));
        if (ArrestMode == "parada")
            Say($"parada: {(firstCare.ContainsKey(arrestPatients[0].Label) ? "atendida apesar da ordem Aguardar" : "FALHA: ignorada pela ordem Aguardar")}; "
                + $"interrupções da RCP durante a parada: {cprInterruptions} {(cprInterruptions == 0 ? "(ok)" : "(FALHA)")}");
        else if (ArrestMode == "recarga")
            Say($"recarga: bateria trocada no AED: {(batteryLoaded ? "sim" : "NÃO")}; choque dado: {(shocked ? "sim" : "NÃO")}; "
                + $"tanque trocado no Ambu: {(tankLoaded ? "sim" : "NÃO")}; ventilou: {(ventilated ? "sim" : "NÃO")}");
        else if (ArrestMode == "perna")
            foreach (var (label, _) in arrestPatients)
                Say($"perna: torniquete na {label}: {(tourniquetConfirmed.Contains(label) ? "confirmado (ok)" : "NÃO confirmado (FALHA)")}; "
                    + $"tentativas sem evidência: {tourniquetUncertain.GetValueOrDefault(label)}");
        else
            Say($"massa: tanque posto no Ambu: {(tankLoaded ? "sim" : "NÃO")}; atendidos: {firstCare.Count}/{arrestPatients.Count}");
        Finish();
    }

    private static float Affliction(Character c, string id) => c.CharacterHealth.GetAllAfflictions(a => a.Identifier == id).Sum(a => a.Strength);
}
