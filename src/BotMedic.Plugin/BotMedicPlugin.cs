using Barotrauma.Plugins;
using Microsoft.Xna.Framework;

namespace BotMedic;

/// <summary>
/// Ponto de entrada do plugin, instanciado pelo carregador do jogo, e raiz de composição:
/// o único lugar que pede serviços ao jogo (02 §4.3). Por enquanto é só a carcaça.
/// </summary>
public sealed class BotMedicPlugin : IBarotraumaPlugin
{
#if SERVER
    /// <summary>Lado do jogo para o qual esta DLL foi compilada.</summary>
    internal const string Side = "Server";
#else
    /// <summary>Lado do jogo para o qual esta DLL foi compilada.</summary>
    internal const string Side = "Client";
#endif

    /// <summary>Versão do assembly (a mesma do <c>modversion</c> do filelist.xml).</summary>
    internal static string Version => typeof(BotMedicPlugin).Assembly.GetName().Version?.ToString(3) ?? "?";

    private IDebugConsole? console;

    public void Init()
    {
        console = PluginServiceProvider.GetService<IDebugConsole>();
        Commands.Register(console);
        // O jogo já antepõe "[BotMedic] [BotMedic]" (nome do pacote e do assembly).
        console.NewMessage($"carregado ({Side}) v{Version}", Color.LimeGreen);
    }

    public void OnContentLoaded() { }

    public void Dispose()
    {
        if (console is not null)
            Commands.Unregister(console);
        console = null;
    }
}
