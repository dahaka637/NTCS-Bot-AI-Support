using Barotrauma;
using Barotrauma.Plugins;

namespace BotMedic;

/// <summary>
/// Ponto de entrada do plugin, instanciado pelo carregador do jogo, e raiz de composição:
/// o único lugar que pede serviços ao jogo (02 §4.3).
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

    /// <summary>Enquanto a sonda estiver heurística, nova tentativa a cada 30 s (02 §5).</summary>
    private const double ProbeRetrySeconds = 30;

    /// <summary>Versão do assembly (a mesma do <c>modversion</c> do filelist.xml).</summary>
    internal static string Version => typeof(BotMedicPlugin).Assembly.GetName().Version?.ToString(3) ?? "?";

    private IDebugConsole? console;
    private ISimpleHookService? hooks;
    private PluginRoundStartedDelegate? onRoundStarted;
    private PluginOnPreUpdateDelegate? onPreUpdate;
    private Action? retryProbeOnTimer;
    private double nextProbeRetry;

    public void Init()
    {
        try
        {
            console = PluginServiceProvider.GetService<IDebugConsole>();
            Log.Attach(console);
            Commands.Register(console);
            Settings.Register(PluginServiceProvider.GetService<ISettingsService>());

            // O C# do NT sobe depois deste plugin (o LuaCs o carrega mais tarde): a sonda nasce heurística e tenta de novo.
            Runtime.Probe = NtProbe.Create();
            retryProbeOnTimer = RetryProbeOnTimer;
            onRoundStarted = _ => Guard.Run("rodada", RetryProbe);
            onPreUpdate = _ => Guard.Run("quadro", retryProbeOnTimer);
            hooks = PluginServiceProvider.GetService<ISimpleHookService>();
            hooks.RegisterHook(onRoundStarted);
            hooks.RegisterHook(onPreUpdate);

            PluginServiceProvider.GetService<IAIObjectiveRegistrar>().RegisterObjectiveFactory(new RescueFactory());

            Runtime.Enabled = true;
            Log.Info("plugin", $"carregado ({Side}) v{Version}; {string.Join("; ", Runtime.Probe.DiagnosticLines())}");
        }
        catch (Exception ex)
        {
            // Falha na composição degrada na hora (02 §9); o que já foi registrado fica inerte com Enabled desligado.
            Runtime.Degrade($"falha na inicialização: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public void OnContentLoaded() { }

    public void Dispose()
    {
        Runtime.Enabled = false;
        Guard.Run("descarregar", Unloader.RemoveOurObjectives);
        Guard.Run("descarregar", () =>
        {
            if (onRoundStarted is not null) hooks?.DeregisterHook(onRoundStarted);
            if (onPreUpdate is not null) hooks?.DeregisterHook(onPreUpdate);
        });
        Guard.Run("descarregar", () =>
        {
            if (console is not null) Commands.Unregister(console);
        });

        // A limpeza final roda sempre, mesmo que algum passo acima tenha falhado.
        Settings.Detach();
        Runtime.Reset();
        Guard.Reset();
        Log.Detach();
        console = null;
        hooks = null;
        onRoundStarted = null;
        onPreUpdate = null;
        retryProbeOnTimer = null;
    }

    private static void RetryProbe()
    {
        if (!Runtime.IsMultiplayerClient) Runtime.Probe?.RetryIfHeuristic();
    }

    // Roda a cada quadro: sem alocação.
    private void RetryProbeOnTimer()
    {
        if (Runtime.Probe?.Mode != ProbeModes.Heuristic) return;
        var now = Runtime.RealTime;
        if (now < nextProbeRetry) return;
        nextProbeRetry = now + ProbeRetrySeconds;
        RetryProbe();
    }
}
