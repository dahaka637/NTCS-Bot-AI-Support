using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using System.Reflection;

namespace BotMedic.Smoke;

/// <summary>
/// Harness de teste, só servidor, instalado apenas durante o smoke: inicia uma rodada sem jogadores,
/// relata bot a bot se a IA recebeu o objetivo do BotMedic e roda <c>botmedic status</c>.
/// Termina com a linha <c>smoke: fim</c>.
/// </summary>
public sealed class SmokePlugin : IBarotraumaPlugin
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

    private enum Phase { Lobby, Starting, ScenarioA, ScenarioB, ScenarioBKilled, ScenarioC, Done }

    /// <summary>Tempo para escolher e aplicar a ressuscitação no cenário C.</summary>
    private const double ArrestSeconds = 30;

    private static readonly Identifier CardiacArrest = "cardiacarrest".ToIdentifier();

    private IDebugConsole? console;
    private ISimpleHookService? hooks;
    private PluginOnPostUpdateDelegate? onUpdate;
    private Phase phase = Phase.Lobby;
    private double phaseAt = -1;
    private Character? patientA;
    private Character? patientB;
    private Character? patientC;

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
        switch (phase)
        {
            case Phase.Lobby when elapsed >= LobbyWaitSeconds:
                var result = server.TryStartGame();
                Say($"TryStartGame: {result}");
                if (result != GameServer.TryStartGameResult.Success) Finish();
                else Next(Phase.Starting, now);
                break;
            case Phase.Starting when server.GameStarted && elapsed >= RoundWaitSeconds:
                ReportInjection();
                patientA = Patients().FirstOrDefault();
                Say($"cenário A: {StartBleeding(patientA)}");
                Next(Phase.ScenarioA, now);
                break;
            case Phase.ScenarioA when elapsed >= ApproachSeconds:
                Say($"cenário A: paciente {Describe(patientA)}");
                ReportMedics("cenário A");
                if (patientA is not null)
                    foreach (var line in BotMedic("PatientLines", patientA.Name)) Say($"cenário A: {line}");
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
                    foreach (var line in BotMedic("PatientLines", patientC.Name)) Say($"cenário C: {line}");
                Say($"cenário C: simple physics dos médicos: {string.Join(", ", Bots().Where(IsMedic).Select(m => $"{m.Name}={m.AnimController.SimplePhysicsEnabled}"))}");
                foreach (var line in BotMedic("StatusLines")) Say($"status: {line}");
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

    private static IEnumerable<Character> Patients() => Bots().Where(c => !IsMedic(c));

    private static string StartBleeding(Character? patient)
    {
        var limb = patient?.AnimController.GetLimb(LimbType.LeftArm);
        if (patient is null || limb is null) return "sem paciente";
        patient.CharacterHealth.ApplyAffliction(limb, AfflictionPrefab.Prefabs[Bleeding].Instantiate(30f));
        return $"bleeding 30 no braço esquerdo de {patient.Name}";
    }

    private static string Describe(Character? patient) => patient is null ? "nenhum"
        : $"{patient.Name}, vivo {!patient.IsDead}, bleeding {patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == Bleeding).Sum(a => a.Strength):0.#}, compartimento {patient.CurrentHull?.DisplayName ?? "fora do sub"}";

    private static string StartArrest(Character? patient)
    {
        var torso = patient?.AnimController.GetLimb(LimbType.Torso);
        if (patient is null || torso is null) return "sem paciente";
        patient.CharacterHealth.ApplyAffliction(torso, AfflictionPrefab.Prefabs[CardiacArrest].Instantiate(100f));
        return $"parada cardíaca em {patient.Name}";
    }

    private void ReportInjection()
    {
        var bots = Bots().ToList();
        Say($"{bots.Count(HasBotMedicObjective)}/{bots.Count} bots com o objetivo do BotMedic");
    }

    private void ReportMedics(string scenario)
    {
        if (!Bots().Any(IsMedic)) Say($"{scenario}: INCONCLUSIVO, nenhum médico entre os bots");
        foreach (var medic in Bots().Where(IsMedic))
        {
            var loop = ((HumanAIController)medic.AIController).ObjectiveManager.Objectives.OfType<AIObjectiveLoop<Character>>()
                .FirstOrDefault(o => o.GetType().Assembly.GetName().Name == "BotMedic");
            Say($"{scenario}: {medic.Name} enxerga {loop?.Targets.Count ?? 0} alvos; objetivo atual: {((HumanAIController)medic.AIController).ObjectiveManager.CurrentObjective?.DebugTag ?? "nenhum"}");
            if (loop is not null && patientA is not null && scenario == "cenário A")
            {
                var valid = loop.GetType().GetMethod("IsValidTarget", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(loop, [patientA]);
                var unsafeHull = ((HumanAIController)medic.AIController).UnsafeHulls.Contains(patientA.CurrentHull!);
                Say($"{scenario}: IsValidTarget({patientA.Name}) = {valid}; compartimento inseguro para o médico: {unsafeHull}");
            }
            foreach (var line in BotMedic("WhyLines", medic.Name)) Say($"{scenario}: {line}");
        }
    }

    private void Finish()
    {
        phase = Phase.Done;
        Say("fim");
    }

    // O console do jogo é interno: chama por reflexão os mesmos métodos dos comandos do BotMedic (só no harness).
    private static IEnumerable<string> BotMedic(string method, params object[] args)
    {
        var botMedic = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "BotMedic");
        var target = botMedic?.GetType("BotMedic.Commands")?.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        return target?.Invoke(null, args) as IEnumerable<string> ?? [$"BotMedic.Commands.{method} não encontrado"];
    }

    // Harness fora do produto: identifica o objetivo pelo assembly, sem referenciar o BotMedic.
    private static bool HasBotMedicObjective(Character bot) =>
        ((HumanAIController)bot.AIController).ObjectiveManager.Objectives.Any(o => o.GetType().Assembly.GetName().Name == "BotMedic");

    private void Say(string message) => console?.NewMessage($"smoke: {message}");
}
