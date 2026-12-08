using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using System.Reflection;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Harness de teste, só servidor, instalado apenas durante o smoke: inicia uma rodada sem jogadores,
/// relata bot a bot se a IA recebeu o objetivo do NtcsBotAi e roda <c>ntcsbotai status</c>.
/// Termina com a linha <c>smoke: fim</c>.
/// </summary>
public sealed partial class SmokePlugin : IBarotraumaPlugin
{
    /// <summary>Espera o servidor terminar de subir antes de iniciar a rodada.</summary>
    private const double LobbyWaitSeconds = 10;

    /// <summary>Espera os bots nascerem e a sonda tentar de novo no início da rodada.</summary>
    private const double RoundWaitSeconds = 20;

    /// <summary>Tempo para o médico chegar, buscar o item e aplicar no cenário A.</summary>
    private const double ApproachSeconds = 40;

    /// <summary>No cenário B, o paciente morre no meio da aproximação.</summary>
    private const double KillAfterSeconds = 3;

    private static readonly Identifier Bleeding = "bleeding".ToIdentifier();
    private static readonly Identifier MedicalDoctor = "medicaldoctor".ToIdentifier();

    private enum Phase { Lobby, Starting, ScenarioA, ScenarioB, ScenarioBKilled, ScenarioC, ScenarioD, NtSilent, ScenarioE, ScenarioF, ScenarioG, SwitchedOff, Degraded, Grenade, Triage, Ballast, Surgery, Done, Arrest }

    /// <summary>Tempo para escolher e aplicar a ressuscitação no cenário C.</summary>
    private const double ArrestSeconds = 30;

    private static readonly PropertyInfo EndRoundTimer = typeof(GameServer).GetProperty(nameof(GameServer.EndRoundTimer))!;

    private static readonly Identifier CardiacArrest = "cardiacarrest".ToIdentifier();

    /// <summary>Tempo para o médico pegar o traje e arrastar o paciente para fora do compartimento sem oxigênio (cenário D).</summary>
    private const double SecureSeconds = 75;

    private const double SuitCheckSeconds = 5;

    /// <summary>Tempo para um não-médico achar o torniquete e aplicar (cenário E) e janela em que ninguém deve agir (cenário F).</summary>
    private const double NonMedicSeconds = 45;

    /// <summary>Janela para três pacientes receberem atendimento sem evidência (nt-silent) e a vivacidade disparar.</summary>
    private const double NtSilentSeconds = 75;

    /// <summary>Cenário G: tempo para o médico substituto chegar e tirar o traje sem oxigênio do paciente desmaiado.</summary>
    private const double SuitSeconds = 45;

    private static readonly string[] GKeywords = ["traje", "tanque", "assegurar", "seguro", "nada acionável", "veto", "passo Secure"];

    private static readonly Identifier ArterialCut = "arterialcut".ToIdentifier();

    private IDebugConsole? console;
    private ISimpleHookService? hooks;
    private PluginOnPostUpdateDelegate? onUpdate;
    private Phase phase = Phase.Lobby;
    private double phaseAt = -1;
    private Character? patientA;
    private Character? patientB;
    private Character? patientC;
    private Character? patientD;
    private Character? patientE;
    private Character? patientF;
    private Character? patientG;
    private bool suitGiven;
    private Hull? unsafeHull;
    private double nextSuitCheck;
    private double degradedAt = -1;
    private List<Character> silentPatients = [];
    private double tourniquetSeenAt = -1;

    public void Init()
    {
        console = PluginServiceProvider.GetService<IDebugConsole>();
        hooks = PluginServiceProvider.GetService<ISimpleHookService>();
        onUpdate = _ => Tick();
        hooks.RegisterHook(onUpdate);
        Say("harness carregado");
    }

    public void OnContentLoaded() { }

    public void Dispose()
    {
        if (onUpdate is not null) hooks?.DeregisterHook(onUpdate);
    }

    private void Tick()
    {
        if (phase == Phase.Done || GameMain.Server is not { } server) return;
        var now = Environment.TickCount64 / 1000.0;
        if (phaseAt < 0) phaseAt = now;
        var elapsed = now - phaseAt;
        // Sem clientes, o servidor encerra a rodada por "nenhum jogador de pé" depois de ~120 s; o harness segura a rodada.
        if (server.GameStarted) EndRoundTimer.SetValue(server, 0f);
        // Cenário D: quando o paciente desmaia (antes disso ele sai andando), tira o oxigênio do compartimento (segurança 39, abaixo do corte 40).
        // Água não serve: forçada a cada quadro, vaza pelas portas e alaga o submarino inteiro.
        if (phase == Phase.ScenarioD && unsafeHull is null && patientD is { IsIncapacitated: true, CurrentHull: { } hull })
        {
            unsafeHull = hull;
            Say($"cenário D: {patientD.Name} desmaiou; compartimento sem oxigênio: {hull.DisplayName}");
        }
        if (unsafeHull is not null) unsafeHull.Oxygen = 0;
        // Cenário E: quando o tourniqueted aparece no braço (para comparar com a hora da aplicação no rastro).
        if (phase == Phase.ScenarioE && tourniquetSeenAt < 0 && patientE?.AnimController.GetLimb(LimbType.LeftArm) is { } arm
            && patientE.CharacterHealth.GetAffliction("tourniqueted".ToIdentifier(), arm) is { Strength: >= 1 })
        {
            tourniquetSeenAt = now;
            Say($"cenário E: tourniqueted apareceu ({NtcsBotAiNow():0.0} s no relógio do NtcsBotAi)");
        }
        // Cenário G: consciente, a IA do paciente largaria o traje sem tanque; ele só é vestido depois do desmaio.
        if (phase == Phase.ScenarioG && !suitGiven && patientG is { IsIncapacitated: true } fainted)
        {
            suitGiven = true;
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["divingsuit"], fainted.Inventory, onSpawned: suit =>
                Say($"cenário G: {fainted.Name} desmaiou; traje sem tanque vestido: {fainted.Inventory.TryPutItem(suit, fainted, [InvSlotType.OuterClothes])}"));
        }
        // Sem necessidade, os bots tiram e guardam o traje: repõe enquanto durar o cenário D.
        if (phase == Phase.ScenarioD && now >= nextSuitCheck)
        {
            nextSuitCheck = now + SuitCheckSeconds;
            GiveDivingSuits();
        }
        switch (phase)
        {
            case Phase.Grenade:
                TickGrenade(now);
                break;
            case Phase.Triage:
                TickTriage(now);
                break;
            case Phase.Ballast:
                TickBallast(now);
                break;
            case Phase.Arrest:
                TickArrest(now);
                break;
            case Phase.Surgery:
                TickSurgery(now);
                break;
            case Phase.Lobby when elapsed >= LobbyWaitSeconds:
                var result = server.TryStartGame();
                Say($"TryStartGame: {result}");
                if (result != GameServer.TryStartGameResult.Success) Finish();
                else Next(Phase.Starting, now);
                break;
            case Phase.Starting when server.GameStarted && elapsed >= RoundWaitSeconds:
                ReportInjection();
                // Sem jogadores, todo bot fica em física simplificada (sem ragdoll: sem arrasto nem RCP). Desliga para os testes,
                // menos no modo lastro, que confere a física completa ligada pelo próprio NtcsBotAi no socorrista.
                foreach (var bot in BallastMode ? Enumerable.Empty<Character>() : Bots())
                {
                    bot.Params.SimplePhysicsDistanceIndoors = float.MaxValue;
                    bot.Params.SimplePhysicsDistanceOutdoors = float.MaxValue;
                }
                if (GrenadeMode)
                {
                    StartGrenade(now);
                    if (phase != Phase.Done) Next(Phase.Grenade, now);
                    break;
                }
                if (TriageMode is not null)
                {
                    StartTriage(now);
                    if (phase != Phase.Done) Next(Phase.Triage, now);
                    break;
                }
                if (BallastMode)
                {
                    StartBallast(now);
                    if (phase != Phase.Done) Next(Phase.Ballast, now);
                    break;
                }
                if (ArrestMode is not null)
                {
                    StartArrest(now);
                    if (phase != Phase.Done) Next(Phase.Arrest, now);
                    break;
                }
                if (SurgeryMode is not null)
                {
                    StartSurgery(now);
                    if (phase != Phase.Done) Next(Phase.Surgery, now);
                    break;
                }
                patientA = Patients().FirstOrDefault();
                Say($"cenário A: {StartBleeding(patientA)}");
                Next(Phase.ScenarioA, now);
                break;
            case Phase.ScenarioA when elapsed >= ApproachSeconds:
                Say($"cenário A: paciente {Describe(patientA)}");
                ReportMedics("cenário A");
                if (patientA is not null)
                    foreach (var line in NtcsBotAi("PatientLines", patientA.Name)) Say($"cenário A: {line}");
                patientB = Patients().Skip(1).FirstOrDefault();
                Say($"cenário B: {StartBleeding(patientB)}");
                Next(Phase.ScenarioB, now);
                break;
            case Phase.ScenarioB when elapsed >= KillAfterSeconds:
                patientB?.Kill(CauseOfDeathType.Unknown, null);
                Say($"cenário B: {patientB?.Name} morto durante a aproximação");
                Next(Phase.ScenarioBKilled, now);
                break;
            case Phase.ScenarioBKilled when elapsed >= 2:
                ReportMedics("cenário B");
                patientC = Patients().Skip(2).FirstOrDefault();
                Say($"cenário C: {StartArrest(patientC)}");
                Next(Phase.ScenarioC, now);
                break;
            case Phase.ScenarioC when elapsed >= ArrestSeconds:
                ReportMedics("cenário C");
                if (patientC is not null)
                    foreach (var line in NtcsBotAi("PatientLines", patientC.Name)) Say($"cenário C: {line}");
                Say($"cenário C: simple physics dos médicos: {string.Join(", ", Bots().Where(IsMedic).Select(m => $"{m.Name}={m.AnimController.SimplePhysicsEnabled}"))}");
                patientD = Patients().Skip(3).FirstOrDefault();
                Say($"cenário D: {StartArrest(patientD)}");
                Next(Phase.ScenarioD, now);
                break;
            case Phase.ScenarioD when elapsed >= SecureSeconds:
                Say($"cenário D: paciente {Describe(patientD)}; fora do compartimento sem oxigênio: {patientD?.CurrentHull != unsafeHull}");
                ReportMedics("cenário D");
                Say($"cenário D: médicos de traje: {string.Join(", ", Bots().Where(IsMedic).Select(m => $"{m.Name}={HumanAIController.HasDivingSuit(m)}"))}");
                foreach (var bot in Bots())
                    foreach (var line in FullTrace(bot).Where(l => patientD is not null && l.Contains(patientD.Name)).Distinct())
                        Say($"cenário D: rastro de {bot.Name}: {line}");
                foreach (var medic in Bots().Where(IsMedic))
                    Say($"cenário D: roupa de {medic.Name}: {string.Join(", ", medic.Inventory.AllItems.Where(i => i.HasTag(Tags.DivingGear)).Select(i => $"{i.Name}[{string.Join("+", i.OwnInventory?.AllItems.Select(c => c.Name) ?? [])}] vestido {medic.HasEquippedItem(i)}"))}");
                if (patientD is not null)
                {
                    foreach (var line in NtcsBotAi("PatientLines", patientD.Name)) Say($"cenário D: {line}");
                    // O paciente pode ter ficado com um não-médico: mostra o rastro de quem cuidou dele.
                    foreach (var bot in Bots().Where(b => !IsMedic(b)))
                        foreach (var line in NtcsBotAi("WhyLines", bot.Name).Where(l => l.Contains(patientD.Name)))
                            Say($"cenário D: {bot.Name}: {line}");
                }
                unsafeHull = null;
                // Cenário E (CEN-12): sem médico, um não-médico com torniquete socorre o corte arterial.
                foreach (var medic in Bots().Where(IsMedic).ToList()) medic.Kill(CauseOfDeathType.Unknown, null);
                patientE = Crew().FirstOrDefault(c => c != patientD && !c.IsIncapacitated);
                GiveTourniquets(Crew().Where(c => c != patientE));
                Say($"cenário E: médicos mortos; {StartArterialCut(patientE)}");
                Next(Phase.ScenarioE, now);
                break;
            case Phase.ScenarioE when elapsed >= NonMedicSeconds:
                ReportNonMedics("cenário E", patientE);
                // Cenário F (CEN-12): com ajuda de não-médicos e autocuidado desligados, ninguém socorre.
                SetNtcsBotAiSetting("nonMedic", false);
                SetNtcsBotAiSetting("selfCare", false);
                patientF = Crew().FirstOrDefault(c => c != patientD && c != patientE && !c.IsIncapacitated);
                Say($"cenário F: não-médicos e autocuidado desligados; {StartArterialCut(patientF)}");
                Next(Phase.ScenarioF, now);
                break;
            case Phase.ScenarioF when elapsed >= NonMedicSeconds:
                ReportNonMedics("cenário F", patientF);
                SetNtcsBotAiSetting("nonMedic", true);
                SetNtcsBotAiSetting("selfCare", true);
                // Cenário G: paciente desmaiado com traje sem tanque num compartimento com ar → o médico substituto tira o traje.
                patientG = Crew().FirstOrDefault(c => c != patientD && c != patientE && c != patientF && !c.IsIncapacitated);
                Say($"cenário G: {StartArrest(patientG)}");
                Next(Phase.ScenarioG, now);
                break;
            case Phase.ScenarioG when elapsed >= SuitSeconds:
                foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("médico substituto"))) Say($"cenário G: {line}");
                if (patientG is not null)
                {
                    Say($"cenário G: {patientG.Name} vivo {!patientG.IsDead}, desmaiado {patientG.IsIncapacitated}, ainda de traje {HumanAIController.HasItem(patientG, Tags.HeavyDivingGear, out _, requireEquipped: true)}");
                    foreach (var bot in Bots())
                        foreach (var line in FullTrace(bot).Where(l => l.Contains(patientG.Name) && GKeywords.Any(k => l.Contains(k, StringComparison.OrdinalIgnoreCase))).Distinct())
                            Say($"cenário G: rastro de {bot.Name}: {line}");
                }
                // ntcsbotai.enabled desligado: os atendimentos são largados e o status mostra inativo.
                SetNtcsBotAiSetting("enabled", false);
                Next(Phase.SwitchedOff, now);
                break;
            case Phase.SwitchedOff when elapsed >= 3:
                foreach (var line in NtcsBotAi("StatusLines")) Say($"status: {line}");
                SetNtcsBotAiSetting("enabled", true);
                // Por último antes da degradação: "NT sem resposta" vale para o resto da rodada e tiraria o torniquete do cenário E.
                // Vivacidade: com nt-silent o Verify ignora as evidências; 3 pacientes distintos incertos → "NT sem resposta".
                // Corte arterial pede torniquete, que depende do handler do NT (a cola antibiótica não conta, 03 §8).
                SetRuntimeField("DebugNtSilent", true);
                // Três pacientes distintos; sem tripulantes novos bastantes, completa com qualquer bot de pé do submarino.
                silentPatients = Crew().Where(c => c != patientD && c != patientE && c != patientF && c != patientG && !c.IsIncapacitated)
                    .Concat(Bots().Where(c => c.Submarine == Submarine.MainSub && !c.IsIncapacitated)).Distinct().Take(3).ToList();
                GiveTourniquets(Crew());
                // Braço direito: o esquerdo pode já estar com torniquete dos cenários E e F.
                foreach (var patient in silentPatients) Say($"nt-silent: {StartArterialCut(patient, LimbType.RightArm)}");
                Next(Phase.NtSilent, now);
                break;
            case Phase.NtSilent when elapsed >= NtSilentSeconds:
                foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("NT sem resposta") || l.StartsWith("catálogo") || l.StartsWith("depuração") || l.StartsWith("tick") || l.StartsWith("posses")))
                    Say($"nt-silent: {line}");
                Say($"nt-silent: {Bots().Count()} bots vivos (médicos mortos no cenário E)");
                foreach (var bot in Bots())
                    foreach (var line in FullTrace(bot).Where(l => silentPatients.Any(p => l.Contains(p.Name)) && (l.Contains("aplicou") || l.Contains("incerto") || l.Contains("atribuído") || l.Contains("veto") || l.Contains("nada acionável") || l.Contains("autocuidado"))).Distinct())
                        Say($"nt-silent: rastro de {bot.Name}: {line}");
                SetRuntimeField("DebugNtSilent", false);
                Next(Phase.Degraded, now);
                break;
            case Phase.Degraded when elapsed >= 8 && degradedAt < 0:
                // Mesmo caminho do `ntcsbotai debug throw`: 25 exceções pelo Guard real (mais que o disjuntor, 20 em 60 s).
                Say("exceções esperadas a partir daqui (teste de degradação)");
                Say($"degradação: posses antes: {string.Join("; ", NtcsBotAi("StatusLines").Where(l => l.StartsWith("posses")))}");
                var guardRun = NtcsBotAiType("NtcsBotAi.Guard")?.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static, [typeof(string), typeof(Action)]);
                for (var i = 0; i < 25; i++)
                    guardRun?.Invoke(null, ["debug", (Action)(() => throw new InvalidOperationException("exceção de teste (smoke)"))]);
                degradedAt = now;
                break;
            case Phase.Degraded when degradedAt >= 0 && now - degradedAt >= 3:
                foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("ativo") || l.StartsWith("posses"))) Say($"degradação: {line}");
                foreach (var bot in Bots())
                    foreach (var line in FullTrace(bot).Where(l => l.Contains("degradado")).Distinct())
                        Say($"degradação: rastro de {bot.Name}: {line}");
                var holding = Bots().Where(b => b.SelectedCharacter is not null).Select(b => $"{b.Name} → {b.SelectedCharacter!.Name}").ToList();
                Say($"degradação: bots segurando alguém: {(holding.Count == 0 ? "nenhum" : string.Join(", ", holding))}");
                Finish();
                break;
        }
    }

    private void Next(Phase next, double now)
    {
        phase = next;
        phaseAt = now;
    }

    private static IEnumerable<Character> Bots() => Character.CharacterList.Where(c => c.AIController is HumanAIController && !c.IsDead);

    private static bool IsMedic(Character c) => c.Info?.Job?.Prefab.Identifier == MedicalDoctor;

    // Só pacientes no submarino de algum médico: o shuttle desacoplado é outro submarino, e o veto ali é correto.
    private static IEnumerable<Character> Patients() => Bots().Where(c => !IsMedic(c) && Bots().Any(m => IsMedic(m) && m.Submarine == c.Submarine));

    private static string StartBleeding(Character? patient)
    {
        var limb = patient?.AnimController.GetLimb(LimbType.LeftArm);
        if (patient is null || limb is null) return "sem paciente";
        patient.CharacterHealth.ApplyAffliction(limb, AfflictionPrefab.Prefabs[Bleeding].Instantiate(30f));
        return $"bleeding 30 no braço esquerdo de {patient.Name}";
    }

    // Tripulação não-médica do submarino principal (exclui o shuttle).
    private static IEnumerable<Character> Crew() => Bots().Where(c => !IsMedic(c) && c.Submarine == Submarine.MainSub);

    private static string StartArterialCut(Character? patient, LimbType limbType = LimbType.LeftArm)
    {
        var limb = patient?.AnimController.GetLimb(limbType);
        if (patient is null || limb is null) return "sem paciente";
        patient.CharacterHealth.ApplyAffliction(limb, AfflictionPrefab.Prefabs[ArterialCut].Instantiate(50f));
        return $"corte arterial no {(limbType == LimbType.LeftArm ? "braço esquerdo" : "braço direito")} de {patient.Name}";
    }

    private static void GiveTourniquets(IEnumerable<Character> bots)
    {
        foreach (var bot in bots.ToList())
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["tourniquet"], bot.Inventory);
    }

    private void ReportNonMedics(string scenario, Character? patient)
    {
        if (patient is null) { Say($"{scenario}: INCONCLUSIVO, sem paciente"); return; }
        var acting = NtcsBotAi("StatusLines").FirstOrDefault(l => l.StartsWith("médico substituto")) ?? "médico substituto: nenhum";
        Say($"{scenario}: {acting}");
        Say($"{scenario}: paciente {patient.Name}, vivo {!patient.IsDead}, corte arterial {patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == ArterialCut).Sum(a => a.Strength):0.#}");
        foreach (var line in NtcsBotAi("PatientLines", patient.Name).Where(l => !l.StartsWith("leituras"))) Say($"{scenario}: {line}");
        foreach (var bot in Bots())
            foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name) && (l.Contains("atribuído") || l.Contains("aplicou") || l.Contains("veto") || l.Contains("escolha:") || l.Contains("evidência") || l.Contains("confirmado") || l.Contains("falhou"))).Distinct())
                Say($"{scenario}: rastro de {bot.Name}: {line}");
    }

    private static double NtcsBotAiNow() =>
        NtcsBotAiType("NtcsBotAi.RoundCoordinator")?.GetProperty("Now", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is double t ? t : -1;

    private static Type? NtcsBotAiType(string name) =>
        AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "NtcsBotAi")?.GetType(name);

    // O harness liga e desliga as configurações do NtcsBotAi pelas instâncias registradas (campos de NtcsBotAi.Settings).
    private static void SetNtcsBotAiSetting(string field, bool value)
    {
        if (NtcsBotAiType("NtcsBotAi.Settings")?.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is BooleanSetting setting)
            setting.Value = value;
    }

    private static void SetRuntimeField(string field, bool value) =>
        NtcsBotAiType("NtcsBotAi.Runtime")?.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, value);

    private static string Describe(Character? patient) => patient is null ? "nenhum"
        : $"{patient.Name}, vivo {!patient.IsDead}, bleeding {patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == Bleeding).Sum(a => a.Strength):0.#}, compartimento {patient.CurrentHull?.DisplayName ?? "fora do sub"}";

    private static string StartArrest(Character? patient)
    {
        var torso = patient?.AnimController.GetLimb(LimbType.Torso);
        if (patient is null || torso is null) return "sem paciente";
        patient.CharacterHealth.ApplyAffliction(torso, AfflictionPrefab.Prefabs[CardiacArrest].Instantiate(100f));
        return $"parada cardíaca em {patient.Name}";
    }

    // CEN-09: o médico só entra em compartimento perigoso com traje (veto do jogo base). Sem necessidade, os bots tiram o traje:
    // veste de novo o que está no inventário e só cria um traje novo (com tanque) para quem não tem nenhum.
    private void GiveDivingSuits()
    {
        foreach (var medic in Bots().Where(IsMedic).Where(m => !HumanAIController.HasDivingSuit(m)).ToList())
        {
            if (medic.Inventory.FindItem(i => i.HasTag(Tags.HeavyDivingGear), recursive: false) is { } owned)
            {
                Say($"cenário D: {medic.Name} veste o traje de novo: {medic.Inventory.TryPutItem(owned, medic, [InvSlotType.OuterClothes])}");
                continue;
            }
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["divingsuit"], medic.Inventory, onSpawned: suit =>
            {
                Say($"cenário D: traje para {medic.Name}; vestido: {medic.Inventory.TryPutItem(suit, medic, [InvSlotType.OuterClothes])}");
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], suit.OwnInventory);
            });
        }
    }

    private void ReportInjection()
    {
        var bots = Bots().ToList();
        Say($"{bots.Count(HasNtcsBotAiObjective)}/{bots.Count} bots com o objetivo do NtcsBotAi");
    }

    private void ReportMedics(string scenario)
    {
        if (!Bots().Any(IsMedic)) Say($"{scenario}: INCONCLUSIVO, nenhum médico entre os bots");
        foreach (var medic in Bots().Where(IsMedic))
        {
            var loop = ((HumanAIController)medic.AIController).ObjectiveManager.Objectives.OfType<AIObjectiveLoop<Character>>()
                .FirstOrDefault(o => o.GetType().Assembly.GetName().Name == "NtcsBotAi");
            Say($"{scenario}: {medic.Name} enxerga {loop?.Targets.Count ?? 0} alvos; objetivo atual: {((HumanAIController)medic.AIController).ObjectiveManager.CurrentObjective?.DebugTag ?? "nenhum"}");
            if (loop is not null && patientA is not null && scenario == "cenário A")
            {
                var valid = loop.GetType().GetMethod("IsValidTarget", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(loop, [patientA]);
                var unsafeHull = ((HumanAIController)medic.AIController).UnsafeHulls.Contains(patientA.CurrentHull!);
                Say($"{scenario}: IsValidTarget({patientA.Name}) = {valid}; compartimento inseguro para o médico: {unsafeHull}");
            }
            foreach (var line in NtcsBotAi("WhyLines", medic.Name)) Say($"{scenario}: {line}");
        }
    }

    private void Finish()
    {
        phase = Phase.Done;
        Say("fim");
    }

    // O console do jogo é interno: chama por reflexão os mesmos métodos dos comandos do NtcsBotAi (só no harness).
    private static IEnumerable<string> NtcsBotAi(string method, params object[] args)
    {
        var pluginAssembly = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "NtcsBotAi");
        var target = pluginAssembly?.GetType("NtcsBotAi.Commands")?.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        return target?.Invoke(null, args) as IEnumerable<string> ?? [$"NtcsBotAi.Commands.{method} não encontrado"];
    }

    // O `why` mostra só as 10 últimas linhas; o harness lê o rastro inteiro (Runtime.Round.Trace.ForMedic) por reflexão.
    private static IEnumerable<string> FullTrace(Character medic)
    {
        var pluginAssembly = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "NtcsBotAi");
        var round = pluginAssembly?.GetType("NtcsBotAi.Runtime")?.GetField("Round", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        var trace = round?.GetType().GetProperty("Trace", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(round);
        return trace?.GetType().GetMethod("ForMedic", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(trace, [(int)medic.ID]) as IEnumerable<string> ?? ["rastro indisponível"];
    }

    // Harness fora do produto: identifica o objetivo pelo assembly, sem referenciar o NtcsBotAi.
    private static bool HasNtcsBotAiObjective(Character bot) =>
        ((HumanAIController)bot.AIController).ObjectiveManager.Objectives.Any(o => o.GetType().Assembly.GetName().Name == "NtcsBotAi");

    private void Say(string message) => console?.NewMessage($"smoke: {message}");
}
