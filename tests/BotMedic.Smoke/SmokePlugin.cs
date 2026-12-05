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

    private IDebugConsole? console;
    private ISimpleHookService? hooks;
    private PluginOnPostUpdateDelegate? onUpdate;
    private double loadedAt = -1;
    private double startRequestedAt = -1;
    private bool done;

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
        if (done || GameMain.Server is not { } server) return;
        var now = Environment.TickCount64 / 1000.0;
        if (loadedAt < 0) loadedAt = now;

        if (startRequestedAt < 0)
        {
            if (now - loadedAt < LobbyWaitSeconds) return;
            startRequestedAt = now;
            var result = server.TryStartGame();
            Say($"TryStartGame: {result}");
            if (result != GameServer.TryStartGameResult.Success) Finish();
            return;
        }

        if (server.GameStarted && now - startRequestedAt >= RoundWaitSeconds) Report();
    }

    private void Report()
    {
        var bots = Character.CharacterList.Where(c => c.AIController is HumanAIController).ToList();
        foreach (var bot in bots)
            Say($"bot {bot.Name} ({bot.Info?.Job?.Name}): objetivo do BotMedic = {(HasBotMedicObjective(bot) ? "sim" : "não")}");
        Say($"{bots.Count(HasBotMedicObjective)}/{bots.Count} bots com o objetivo do BotMedic");
        foreach (var line in BotMedicStatusLines()) Say($"status: {line}");
        Finish();
    }

    // O console do jogo é interno: lê as mesmas linhas do `botmedic status` por reflexão (só no harness).
    private static IEnumerable<string> BotMedicStatusLines()
    {
        var botMedic = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "BotMedic");
        var statusLines = botMedic?.GetType("BotMedic.Commands")?.GetMethod("StatusLines", BindingFlags.NonPublic | BindingFlags.Static);
        return statusLines?.Invoke(null, null) as IEnumerable<string> ?? ["BotMedic não encontrado"];
    }

    private void Finish()
    {
        done = true;
        Say("fim");
    }

    // Harness fora do produto: identifica o objetivo pelo assembly, sem referenciar o BotMedic.
    private static bool HasBotMedicObjective(Character bot) =>
        ((HumanAIController)bot.AIController).ObjectiveManager.Objectives.Any(o => o.GetType().Assembly.GetName().Name == "BotMedic");

    private void Say(string message) => console?.NewMessage($"smoke: {message}");
}
