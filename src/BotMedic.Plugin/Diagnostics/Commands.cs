using Barotrauma;
using Barotrauma.Plugins;

namespace BotMedic;

/// <summary>Comando de console <c>botmedic</c>: <c>status</c> e, com <c>botmedic.debug</c> ligado, <c>debug throw</c>.</summary>
internal static class Commands
{
    private const string Name = "botmedic";

    /// <summary>Mais que o limite do disjuntor (20 em 60 s): o suficiente para degradar.</summary>
    private const int DebugThrowCount = 25;

    // O jogo chama o handler sem try/catch: uma exceção aqui derrubaria o cliente.
    internal static void Register(IDebugConsole console) =>
        console.RegisterCommand(Name, "botmedic status | botmedic why \"<bot>\" | botmedic debug throw (com botmedic.debug ligado)", CommandFlags.None,
            args => Guard.Run("comando", () => Run(console, args)));

    internal static void Unregister(IDebugConsole console) => console.DeregisterCommand(Name);

    private static void Run(IDebugConsole console, string[] args)
    {
        switch (args)
        {
            case ["status"]:
                foreach (var line in StatusLines()) console.NewMessage(line);
                break;
            case ["why", .. var name] when name.Length > 0:
                foreach (var line in WhyLines(string.Join(' ', name))) console.NewMessage(line);
                break;
            case ["debug", "throw"] when Settings.Debug && !Runtime.IsMultiplayerClient:
                for (var i = 0; i < DebugThrowCount; i++)
                    Guard.Run("debug", () => throw new InvalidOperationException("exceção de teste (botmedic debug throw)"));
                break;
            default:
                console.NewMessage(Settings.Debug ? "Uso: botmedic status | why \"<bot>\" | debug throw" : "Uso: botmedic status | why \"<bot>\"");
                break;
        }
    }

    private static List<string> StatusLines()
    {
        var lines = new List<string> { $"v{BotMedicPlugin.Version} ({BotMedicPlugin.Side})" };
        if (Runtime.IsMultiplayerClient)
        {
            lines.Add("inativo neste cliente: no multiplayer, o BotMedic roda no servidor");
            return lines;
        }

        lines.Add($"ativo: {(Runtime.Enabled ? "sim" : "não")}; degradado: {(Runtime.Degraded ? $"sim ({Runtime.DegradedReason})" : "não")}");
        lines.AddRange(Runtime.Probe?.DiagnosticLines() ?? ["sonda: ausente"]);
        var bots = Runtime.InjectedBots.Count == 0 ? "nenhum" : string.Join(", ", Runtime.InjectedBots);
        lines.Add($"injeção: {Runtime.FactoryHits} objetivos desde o carregamento; bots: {bots}");
        if (Runtime.Round is not { } round)
        {
            lines.Add("rodada: nenhuma");
            return lines;
        }
        var mandates = round.Ownership.Mandates.Select(m => $"{Trace.NameOf(m.Key.MedicId)} → {Trace.NameOf(m.Key.PatientId)}{(m.Suspended ? " (suspensa)" : "")}").ToList();
        lines.Add($"posses: {(mandates.Count == 0 ? "nenhuma" : string.Join("; ", mandates))}");
        return lines;
    }

    /// <summary>Sessão aberta e as últimas 10 decisões do bot.</summary>
    internal static List<string> WhyLines(string name)
    {
        var bot = Character.CharacterList.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (bot is null) return [$"personagem \"{name}\" não encontrado"];
        if (Runtime.Round is not { } round) return ["sem rodada em andamento"];
        var lines = new List<string> { $"{bot.Name}:" };
        if (bot.AIController is HumanAIController ai)
        {
            var manager = ai.ObjectiveManager;
            foreach (var rescue in manager.Objectives.Concat(manager.CurrentOrders.Select(o => o.Objective)).OfType<MedicRescueAllObjective>().Distinct())
                lines.Add($"instância: {(rescue.IsOrderInstance ? "ordem" : "autônoma")}, prioridade {rescue.Priority:0}, canônica {(rescue.IsCanonical ? "sim" : "não")}");
            lines.Add($"mandato: {DutyReader.Mandate(bot, manager)}");
        }
        foreach (var s in round.Sessions.Where(s => s.Key.MedicId == bot.ID && s.Outcome is null))
            lines.Add($"sessão: {Trace.NameOf(s.Key.PatientId)}, passo {s.Step}, posse {(round.Ownership.IsOwner(s.Key) ? "sim" : "não")}");
        lines.AddRange(round.Trace.ForMedic(bot.ID).TakeLast(10));
        return lines;
    }
}
