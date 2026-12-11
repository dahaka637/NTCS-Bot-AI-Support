using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using System.Reflection;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Test harness, server only, installed just during the smoke run: starts a round with no players,
/// reports bot by bot whether the AI received the NtcsBotAi objective, and runs <c>ntcsbotai status</c>.
/// Ends with the line <c>smoke: end</c>.
/// </summary>
public sealed partial class SmokePlugin : IBarotraumaPlugin
{
    /// <summary>Waits for the server to finish starting before starting the round.</summary>
    private const double LobbyWaitSeconds = 10;

    /// <summary>Waits for the bots to spawn and the probe to retry at the start of the round.</summary>
    private const double RoundWaitSeconds = 20;

    /// <summary>Time for the medic to arrive, fetch the item and apply it in scenario A.</summary>
    private const double ApproachSeconds = 40;

    /// <summary>In scenario B, the patient dies midway through the approach.</summary>
    private const double KillAfterSeconds = 3;

    private static readonly Identifier Bleeding = "bleeding".ToIdentifier();
    private static readonly Identifier MedicalDoctor = "medicaldoctor".ToIdentifier();

    private enum Phase { Lobby, Starting, ScenarioA, ScenarioB, ScenarioBKilled, ScenarioC, ScenarioD, NtSilent, ScenarioE, ScenarioF, ScenarioG, SwitchedOff, Degraded, Grenade, Triage, Ballast, Surgery, Done, Arrest, Conserve }

    /// <summary>Time to choose and apply resuscitation in scenario C.</summary>
    private const double ArrestSeconds = 30;

    private static readonly PropertyInfo EndRoundTimer = typeof(GameServer).GetProperty(nameof(GameServer.EndRoundTimer))!;

    private static readonly Identifier CardiacArrest = "cardiacarrest".ToIdentifier();

    /// <summary>Time for the medic to get the suit and drag the patient out of the oxygen-free hull (scenario D).</summary>
    private const double SecureSeconds = 75;

    private const double SuitCheckSeconds = 5;

    /// <summary>Time for a non-medic to find the tourniquet and apply it (scenario E) and the window in which nobody should act (scenario F).</summary>
    private const double NonMedicSeconds = 45;

    /// <summary>Window for three patients to be treated without evidence (nt-silent) and for liveness to trigger.</summary>
    private const double NtSilentSeconds = 75;

    /// <summary>Scenario G: time for the acting medic to arrive and remove the oxygen-less suit from the incapacitated patient.</summary>
    private const double SuitSeconds = 45;

    private static readonly string[] GKeywords = ["suit", "tank", "secure", "safe", "nothing actionable", "veto", "step Secure"];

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
        Say("harness loaded");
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
        // With no clients, the server ends the round for "no player standing" after ~120 s; the harness holds the round.
        if (server.GameStarted) EndRoundTimer.SetValue(server, 0f);
        // Scenario D: when the patient faints (before that they walk away), removes the oxygen from the hull (safety 39, below the cutoff of 40).
        // Water will not do: forced every frame, it leaks through the doors and floods the whole submarine.
        if (phase == Phase.ScenarioD && unsafeHull is null && patientD is { IsIncapacitated: true, CurrentHull: { } hull })
        {
            unsafeHull = hull;
            Say($"scenario D: {patientD.Name} fainted; oxygen-free hull: {hull.DisplayName}");
        }
        if (unsafeHull is not null) unsafeHull.Oxygen = 0;
        // Scenario E: when tourniqueted shows up on the arm (to compare with the application time in the trace).
        if (phase == Phase.ScenarioE && tourniquetSeenAt < 0 && patientE?.AnimController.GetLimb(LimbType.LeftArm) is { } arm
            && patientE.CharacterHealth.GetAffliction("tourniqueted".ToIdentifier(), arm) is { Strength: >= 1 })
        {
            tourniquetSeenAt = now;
            Say($"scenario E: tourniqueted appeared ({NtcsBotAiNow():0.0} s on the NtcsBotAi clock)");
        }
        // Scenario G: while conscious, the patient's AI would drop the tankless suit; it is only put on after the faint.
        if (phase == Phase.ScenarioG && !suitGiven && patientG is { IsIncapacitated: true } fainted)
        {
            suitGiven = true;
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["divingsuit"], fainted.Inventory, onSpawned: suit =>
                Say($"scenario G: {fainted.Name} fainted; tankless suit put on: {fainted.Inventory.TryPutItem(suit, fainted, [InvSlotType.OuterClothes])}"));
        }
        // With no need, the bots take off and stow the suit: puts it back for as long as scenario D lasts.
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
            case Phase.Conserve:
                TickConserve(now);
                break;
            case Phase.Lobby when elapsed >= LobbyWaitSeconds:
                var result = server.TryStartGame();
                Say($"TryStartGame: {result}");
                if (result != GameServer.TryStartGameResult.Success) Finish();
                else Next(Phase.Starting, now);
                break;
            case Phase.Starting when server.GameStarted && elapsed >= RoundWaitSeconds:
                ReportInjection();
                // With no players, every bot stays in simplified physics (no ragdoll: no dragging or CPR). Turns it off for the tests,
                // except in ballast mode, which checks the full physics turned on by NtcsBotAi itself on the rescuer.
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
                if (ConserveMode)
                {
                    StartConserve(now);
                    if (phase != Phase.Done) Next(Phase.Conserve, now);
                    break;
                }
                patientA = Patients().FirstOrDefault();
                Say($"scenario A: {StartBleeding(patientA)}");
                Next(Phase.ScenarioA, now);
                break;
            case Phase.ScenarioA when elapsed >= ApproachSeconds:
                Say($"scenario A: patient {Describe(patientA)}");
                ReportMedics("scenario A");
                if (patientA is not null)
                    foreach (var line in NtcsBotAi("PatientLines", patientA.Name)) Say($"scenario A: {line}");
                patientB = Patients().Skip(1).FirstOrDefault();
                Say($"scenario B: {StartBleeding(patientB)}");
                Next(Phase.ScenarioB, now);
                break;
            case Phase.ScenarioB when elapsed >= KillAfterSeconds:
                patientB?.Kill(CauseOfDeathType.Unknown, null);
                Say($"scenario B: {patientB?.Name} dead during the approach");
                Next(Phase.ScenarioBKilled, now);
                break;
            case Phase.ScenarioBKilled when elapsed >= 2:
                ReportMedics("scenario B");
                patientC = Patients().Skip(2).FirstOrDefault();
                Say($"scenario C: {StartArrest(patientC)}");
                Next(Phase.ScenarioC, now);
                break;
            case Phase.ScenarioC when elapsed >= ArrestSeconds:
                ReportMedics("scenario C");
                if (patientC is not null)
                    foreach (var line in NtcsBotAi("PatientLines", patientC.Name)) Say($"scenario C: {line}");
                Say($"scenario C: medics' simple physics: {string.Join(", ", Bots().Where(IsMedic).Select(m => $"{m.Name}={m.AnimController.SimplePhysicsEnabled}"))}");
                patientD = Patients().Skip(3).FirstOrDefault();
                Say($"scenario D: {StartArrest(patientD)}");
                Next(Phase.ScenarioD, now);
                break;
            case Phase.ScenarioD when elapsed >= SecureSeconds:
                Say($"scenario D: patient {Describe(patientD)}; out of the oxygen-free hull: {patientD?.CurrentHull != unsafeHull}");
                ReportMedics("scenario D");
                Say($"scenario D: medics in suits: {string.Join(", ", Bots().Where(IsMedic).Select(m => $"{m.Name}={HumanAIController.HasDivingSuit(m)}"))}");
                foreach (var bot in Bots())
                    foreach (var line in FullTrace(bot).Where(l => patientD is not null && l.Contains(patientD.Name)).Distinct())
                        Say($"scenario D: trace of {bot.Name}: {line}");
                foreach (var medic in Bots().Where(IsMedic))
                    Say($"scenario D: clothing of {medic.Name}: {string.Join(", ", medic.Inventory.AllItems.Where(i => i.HasTag(Tags.DivingGear)).Select(i => $"{i.Name}[{string.Join("+", i.OwnInventory?.AllItems.Select(c => c.Name) ?? [])}] worn {medic.HasEquippedItem(i)}"))}");
                if (patientD is not null)
                {
                    foreach (var line in NtcsBotAi("PatientLines", patientD.Name)) Say($"scenario D: {line}");
                    // The patient may have ended up with a non-medic: shows the trace of whoever looked after them.
                    foreach (var bot in Bots().Where(b => !IsMedic(b)))
                        foreach (var line in NtcsBotAi("WhyLines", bot.Name).Where(l => l.Contains(patientD.Name)))
                            Say($"scenario D: {bot.Name}: {line}");
                }
                unsafeHull = null;
                // Scenario E (CEN-12): with no medic, a non-medic with a tourniquet treats the arterial cut.
                foreach (var medic in Bots().Where(IsMedic).ToList()) medic.Kill(CauseOfDeathType.Unknown, null);
                patientE = Crew().FirstOrDefault(c => c != patientD && !c.IsIncapacitated);
                GiveTourniquets(Crew().Where(c => c != patientE));
                Say($"scenario E: medics dead; {StartArterialCut(patientE)}");
                Next(Phase.ScenarioE, now);
                break;
            case Phase.ScenarioE when elapsed >= NonMedicSeconds:
                ReportNonMedics("scenario E", patientE);
                // Scenario F (CEN-12): with non-medic help and self-care turned off, nobody treats.
                SetNtcsBotAiSetting("nonMedic", false);
                SetNtcsBotAiSetting("selfCare", false);
                patientF = Crew().FirstOrDefault(c => c != patientD && c != patientE && !c.IsIncapacitated);
                Say($"scenario F: non-medics and self-care off; {StartArterialCut(patientF)}");
                Next(Phase.ScenarioF, now);
                break;
            case Phase.ScenarioF when elapsed >= NonMedicSeconds:
                ReportNonMedics("scenario F", patientF);
                SetNtcsBotAiSetting("nonMedic", true);
                SetNtcsBotAiSetting("selfCare", true);
                // Scenario G: incapacitated patient with a tankless suit in a hull with air → the acting medic removes the suit.
                patientG = Crew().FirstOrDefault(c => c != patientD && c != patientE && c != patientF && !c.IsIncapacitated);
                Say($"scenario G: {StartArrest(patientG)}");
                Next(Phase.ScenarioG, now);
                break;
            case Phase.ScenarioG when elapsed >= SuitSeconds:
                foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("acting medic"))) Say($"scenario G: {line}");
                if (patientG is not null)
                {
                    Say($"scenario G: {patientG.Name} alive {!patientG.IsDead}, incapacitated {patientG.IsIncapacitated}, still in suit {HumanAIController.HasItem(patientG, Tags.HeavyDivingGear, out _, requireEquipped: true)}");
                    foreach (var bot in Bots())
                        foreach (var line in FullTrace(bot).Where(l => l.Contains(patientG.Name) && GKeywords.Any(k => l.Contains(k, StringComparison.OrdinalIgnoreCase))).Distinct())
                            Say($"scenario G: trace of {bot.Name}: {line}");
                }
                // ntcsbotai.enabled off: treatments are dropped and the status shows inactive.
                SetNtcsBotAiSetting("enabled", false);
                Next(Phase.SwitchedOff, now);
                break;
            case Phase.SwitchedOff when elapsed >= 3:
                foreach (var line in NtcsBotAi("StatusLines")) Say($"status: {line}");
                SetNtcsBotAiSetting("enabled", true);
                // Last before degradation: "NT unresponsive" holds for the rest of the round and would take the tourniquet away from scenario E.
                // Liveness: with nt-silent, Verify ignores the evidence; 3 distinct uncertain patients → "NT unresponsive".
                // An arterial cut calls for a tourniquet, which depends on NT's handler (antibiotic glue does not count, 03 §8).
                // nt-silent only acts with the debug setting on, as for a player using the debug command.
                SetNtcsBotAiSetting("debug", true);
                SetRuntimeField("DebugNtSilent", true);
                // Three distinct patients; without enough fresh crew, fills up with any standing bot in the submarine.
                silentPatients = Crew().Where(c => c != patientD && c != patientE && c != patientF && c != patientG && !c.IsIncapacitated)
                    .Concat(Bots().Where(c => c.Submarine == Submarine.MainSub && !c.IsIncapacitated)).Distinct().Take(3).ToList();
                GiveTourniquets(Crew());
                // Right arm: the left may already have a tourniquet from scenarios E and F.
                foreach (var patient in silentPatients) Say($"nt-silent: {StartArterialCut(patient, LimbType.RightArm)}");
                Next(Phase.NtSilent, now);
                break;
            case Phase.NtSilent when elapsed >= NtSilentSeconds:
                foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("NT unresponsive") || l.StartsWith("catalog") || l.StartsWith("debug") || l.StartsWith("average tick") || l.StartsWith("ownership")))
                    Say($"nt-silent: {line}");
                Say($"nt-silent: {Bots().Count()} bots alive (medics dead in scenario E)");
                foreach (var bot in Bots())
                    foreach (var line in FullTrace(bot).Where(l => silentPatients.Any(p => l.Contains(p.Name)) && (l.Contains("applied") || l.Contains("uncertain") || l.Contains("assigned") || l.Contains("veto") || l.Contains("nothing actionable") || l.Contains("self-care"))).Distinct())
                        Say($"nt-silent: trace of {bot.Name}: {line}");
                SetRuntimeField("DebugNtSilent", false);
                Next(Phase.Degraded, now);
                break;
            case Phase.Degraded when elapsed >= 8 && degradedAt < 0:
                // Same path as `ntcsbotai debug throw`: 25 exceptions through the real Guard (more than the circuit breaker, 20 in 60 s).
                Say("expected exceptions from here on (degradation test)");
                Say($"degradation: ownership before: {string.Join("; ", NtcsBotAi("StatusLines").Where(l => l.StartsWith("ownership")))}");
                var guardRun = NtcsBotAiType("NtcsBotAi.Guard")?.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static, [typeof(string), typeof(Action)]);
                for (var i = 0; i < 25; i++)
                    guardRun?.Invoke(null, ["debug", (Action)(() => throw new InvalidOperationException("test exception (smoke)"))]);
                degradedAt = now;
                break;
            case Phase.Degraded when degradedAt >= 0 && now - degradedAt >= 3:
                foreach (var line in NtcsBotAi("StatusLines").Where(l => l.StartsWith("active") || l.StartsWith("ownership"))) Say($"degradation: {line}");
                foreach (var bot in Bots())
                    foreach (var line in FullTrace(bot).Where(l => l.Contains("degraded")).Distinct())
                        Say($"degradation: trace of {bot.Name}: {line}");
                var holding = Bots().Where(b => b.SelectedCharacter is not null).Select(b => $"{b.Name} → {b.SelectedCharacter!.Name}").ToList();
                Say($"degradation: bots holding someone: {(holding.Count == 0 ? "none" : string.Join(", ", holding))}");
                Finish();
                break;
        }
    }

    private void Next(Phase next, double now)
    {
        phase = next;
        phaseAt = now;
    }

    // The crew only: outpost NPCs are bots too, and a scenario that picked an outpost medic would kill the crew's own.
    private static IEnumerable<Character> Bots() =>
        Character.CharacterList.Where(c => c.AIController is HumanAIController && !c.IsDead && c.TeamID == CharacterTeamType.Team1);

    private static bool IsMedic(Character c) => c.Info?.Job?.Prefab.Identifier == MedicalDoctor;

    // Only patients in some medic's submarine: the undocked shuttle is another submarine, and the veto there is correct.
    private static IEnumerable<Character> Patients() => Bots().Where(c => !IsMedic(c) && Bots().Any(m => IsMedic(m) && m.Submarine == c.Submarine));

    private static string StartBleeding(Character? patient)
    {
        var limb = patient?.AnimController.GetLimb(LimbType.LeftArm);
        if (patient is null || limb is null) return "no patient";
        patient.CharacterHealth.ApplyAffliction(limb, AfflictionPrefab.Prefabs[Bleeding].Instantiate(30f));
        return $"bleeding 30 on {patient.Name}'s left arm";
    }

    // Non-medic crew of the main submarine (excludes the shuttle).
    private static IEnumerable<Character> Crew() => Bots().Where(c => !IsMedic(c) && c.Submarine == Submarine.MainSub);

    private static string StartArterialCut(Character? patient, LimbType limbType = LimbType.LeftArm)
    {
        var limb = patient?.AnimController.GetLimb(limbType);
        if (patient is null || limb is null) return "no patient";
        patient.CharacterHealth.ApplyAffliction(limb, AfflictionPrefab.Prefabs[ArterialCut].Instantiate(50f));
        return $"arterial cut on {patient.Name}'s {(limbType == LimbType.LeftArm ? "left arm" : "right arm")}";
    }

    private static void GiveTourniquets(IEnumerable<Character> bots)
    {
        foreach (var bot in bots.ToList())
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["tourniquet"], bot.Inventory);
    }

    private void ReportNonMedics(string scenario, Character? patient)
    {
        if (patient is null) { Say($"{scenario}: INCONCLUSIVE, no patient"); return; }
        var acting = NtcsBotAi("StatusLines").FirstOrDefault(l => l.StartsWith("acting medic")) ?? "acting medic: none";
        Say($"{scenario}: {acting}");
        Say($"{scenario}: patient {patient.Name}, alive {!patient.IsDead}, arterial cut {patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == ArterialCut).Sum(a => a.Strength):0.#}");
        foreach (var line in NtcsBotAi("PatientLines", patient.Name).Where(l => !l.StartsWith("readings"))) Say($"{scenario}: {line}");
        foreach (var bot in Bots())
            foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name) && (l.Contains("assigned") || l.Contains("applied") || l.Contains("veto") || l.Contains("choice:") || l.Contains("evidence") || l.Contains("confirmed") || l.Contains("failed"))).Distinct())
                Say($"{scenario}: trace of {bot.Name}: {line}");
    }

    private static double NtcsBotAiNow() =>
        NtcsBotAiType("NtcsBotAi.RoundCoordinator")?.GetProperty("Now", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is double t ? t : -1;

    private static Type? NtcsBotAiType(string name) =>
        AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "NtcsBotAi")?.GetType(name);

    // The harness turns the NtcsBotAi settings on and off through the registered instances (fields of NtcsBotAi.Settings).
    private static void SetNtcsBotAiSetting(string field, bool value)
    {
        if (NtcsBotAiType("NtcsBotAi.Settings")?.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is BooleanSetting setting)
            setting.Value = value;
    }

    private static void SetRuntimeField(string field, bool value) =>
        NtcsBotAiType("NtcsBotAi.Runtime")?.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, value);

    private static string Describe(Character? patient) => patient is null ? "none"
        : $"{patient.Name}, alive {!patient.IsDead}, bleeding {patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == Bleeding).Sum(a => a.Strength):0.#}, hull {patient.CurrentHull?.DisplayName ?? "outside the sub"}";

    private static string StartArrest(Character? patient)
    {
        var torso = patient?.AnimController.GetLimb(LimbType.Torso);
        if (patient is null || torso is null) return "no patient";
        patient.CharacterHealth.ApplyAffliction(torso, AfflictionPrefab.Prefabs[CardiacArrest].Instantiate(100f));
        return $"cardiac arrest on {patient.Name}";
    }

    // CEN-09: the medic only enters a dangerous hull with a suit (base game veto). With no need, the bots take the suit off:
    // puts back on what is in the inventory and only creates a new suit (with a tank) for whoever has none.
    private void GiveDivingSuits()
    {
        foreach (var medic in Bots().Where(IsMedic).Where(m => !HumanAIController.HasDivingSuit(m)).ToList())
        {
            if (medic.Inventory.FindItem(i => i.HasTag(Tags.HeavyDivingGear), recursive: false) is { } owned)
            {
                Say($"scenario D: {medic.Name} puts the suit back on: {medic.Inventory.TryPutItem(owned, medic, [InvSlotType.OuterClothes])}");
                continue;
            }
            Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["divingsuit"], medic.Inventory, onSpawned: suit =>
            {
                Say($"scenario D: suit for {medic.Name}; worn: {medic.Inventory.TryPutItem(suit, medic, [InvSlotType.OuterClothes])}");
                Entity.Spawner.AddItemToSpawnQueue(ItemPrefab.Prefabs["oxygentank"], suit.OwnInventory);
            });
        }
    }

    private void ReportInjection()
    {
        var bots = Bots().ToList();
        Say($"{bots.Count(HasNtcsBotAiObjective)}/{bots.Count} bots with the NtcsBotAi objective");
    }

    private void ReportMedics(string scenario)
    {
        if (!Bots().Any(IsMedic)) Say($"{scenario}: INCONCLUSIVE, no medic among the bots");
        foreach (var medic in Bots().Where(IsMedic))
        {
            var loop = ((HumanAIController)medic.AIController).ObjectiveManager.Objectives.OfType<AIObjectiveLoop<Character>>()
                .FirstOrDefault(o => o.GetType().Assembly.GetName().Name == "NtcsBotAi");
            Say($"{scenario}: {medic.Name} sees {loop?.Targets.Count ?? 0} targets; current objective: {((HumanAIController)medic.AIController).ObjectiveManager.CurrentObjective?.DebugTag ?? "none"}");
            if (loop is not null && patientA is not null && scenario == "scenario A")
            {
                var valid = loop.GetType().GetMethod("IsValidTarget", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(loop, [patientA]);
                var unsafeHull = ((HumanAIController)medic.AIController).UnsafeHulls.Contains(patientA.CurrentHull!);
                Say($"{scenario}: IsValidTarget({patientA.Name}) = {valid}; hull unsafe for the medic: {unsafeHull}");
            }
            foreach (var line in NtcsBotAi("WhyLines", medic.Name)) Say($"{scenario}: {line}");
        }
    }

    private void Finish()
    {
        phase = Phase.Done;
        Say("end");
    }

    // The game console is internal: calls by reflection the same methods as the NtcsBotAi commands (harness only).
    private static IEnumerable<string> NtcsBotAi(string method, params object[] args)
    {
        var pluginAssembly = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "NtcsBotAi");
        var target = pluginAssembly?.GetType("NtcsBotAi.Commands")?.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        return target?.Invoke(null, args) as IEnumerable<string> ?? [$"NtcsBotAi.Commands.{method} not found"];
    }

    // `why` shows only the last 10 lines; the harness reads the whole trace (Runtime.Round.Trace.ForMedic) by reflection.
    private static IEnumerable<string> FullTrace(Character medic)
    {
        var pluginAssembly = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "NtcsBotAi");
        var round = pluginAssembly?.GetType("NtcsBotAi.Runtime")?.GetField("Round", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        var trace = round?.GetType().GetProperty("Trace", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(round);
        return trace?.GetType().GetMethod("ForMedic", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(trace, [(int)medic.ID]) as IEnumerable<string> ?? ["trace unavailable"];
    }

    // Harness outside the product: identifies the objective by assembly, without referencing NtcsBotAi.
    private static bool HasNtcsBotAiObjective(Character bot) =>
        ((HumanAIController)bot.AIController).ObjectiveManager.Objectives.Any(o => o.GetType().Assembly.GetName().Name == "NtcsBotAi");

    private void Say(string message) => console?.NewMessage($"smoke: {message}");
}
