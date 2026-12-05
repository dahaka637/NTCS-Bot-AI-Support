using Barotrauma;
using Barotrauma.Plugins;

namespace BotMedic;

/// <summary>Configurações do BotMedic no menu do jogo. Por enquanto só <c>botmedic.debug</c>; as demais chegam na Task 18.</summary>
internal static class Settings
{
    private static readonly Identifier DebugId = "botmedic.debug".ToIdentifier();

    private static ISettingsService? service;

    internal static void Register(ISettingsService settingsService)
    {
        service = settingsService;
        settingsService.RegisterSetting(new BooleanSetting(DebugId, false, "BotMedic: comandos de depuração (botmedic debug)"));
    }

    /// <summary>Habilita os subcomandos <c>botmedic debug</c>.</summary>
    internal static bool Debug => service?.RetrieveSetting<BooleanSetting>(DebugId)?.Value ?? false;

    internal static void Detach() => service = null;
}
