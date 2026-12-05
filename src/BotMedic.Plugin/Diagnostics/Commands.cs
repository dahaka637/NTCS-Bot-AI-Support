using Barotrauma.Plugins;

namespace BotMedic;

/// <summary>Comando de console <c>botmedic</c>. Na carcaça, só o subcomando <c>status</c>.</summary>
internal static class Commands
{
    private const string Name = "botmedic";

    internal static void Register(IDebugConsole console) =>
        console.RegisterCommand(Name, "botmedic status: versão e lado do BotMedic.", CommandFlags.None, args => Run(console, args));

    internal static void Unregister(IDebugConsole console) => console.DeregisterCommand(Name);

    private static void Run(IDebugConsole console, string[] args) =>
        console.NewMessage(args is ["status"]
            ? $"v{BotMedicPlugin.Version} ({BotMedicPlugin.Side}): carcaça, ainda sem comportamento."
            : "Uso: botmedic status");
}
