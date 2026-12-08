using Barotrauma;
using Barotrauma.Plugins;
using NtcsBotAi.Core;
using NtcsBotAi.Profiles.Neurotrauma;

namespace NtcsBotAi;

/// <summary>
/// Ponto de entrada do plugin, instanciado pelo carregador do jogo, e raiz de composição:
/// o único lugar que pede serviços ao jogo (02 §4.3).
/// </summary>
public sealed class NtcsBotAiPlugin : IBarotraumaPlugin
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
    internal static string Version => typeof(NtcsBotAiPlugin).Assembly.GetName().Version?.ToString(3) ?? "?";

    private IDebugConsole? console;
    private ISimpleHookService? hooks;
    private PluginRoundStartedDelegate? onRoundStarted;
    private PluginOnPreUpdateDelegate? onPreUpdate;
    private PluginRoundEndedDelegate? onRoundEnded;
    private PluginOnCharacterCreated? onCharacterCreated;
    private PluginHumanCPRSuccessDelegate? onCprSuccess;
    private PluginHumanCPRFailedDelegate? onCprFailed;
    private Action? preUpdate;
    private double nextProbeRetry;

    public void Init()
    {
        try
        {
            console = PluginServiceProvider.GetService<IDebugConsole>();
            Log.Attach(console);
            Commands.Register(console);
            Settings.Register(PluginServiceProvider.GetService<ISettingsService>());

            // Perfil médico ativo, o inspetor de itens dele e o catálogo dos pacotes (validado a cada rodada).
            Runtime.Profile = new NeurotraumaProfile();
            Runtime.Inspector = new NtItemInspector();
            Runtime.Catalog = Catalog.From(Runtime.Profile.Packs);

            // O C# do NT sobe depois deste plugin (o LuaCs o carrega mais tarde): a sonda nasce heurística e tenta de novo.
            Runtime.Probe = NtProbe.Create();
            Runtime.Surgery = NtSurgeryPort.Create();
            preUpdate = PreUpdate;
            onPreUpdate = _ => Guard.Run("quadro", preUpdate);
            onRoundStarted = _ => Guard.Run("rodada", OnRoundStarted);
            onRoundEnded = _ => Guard.Run("rodada", OnRoundEnded);
            onCharacterCreated = c => Guard.Run("personagem", () => Runtime.Round?.OnCharacterCreated(c));
            onCprSuccess = (anim, target) => Guard.Run("rcp", () => OnCpr(anim, target, success: true));
            onCprFailed = (anim, target) => Guard.Run("rcp", () => OnCpr(anim, target, success: false));
            hooks = PluginServiceProvider.GetService<ISimpleHookService>();
            hooks.RegisterHook(onPreUpdate);
            hooks.RegisterHook(onRoundStarted);
            hooks.RegisterHook(onRoundEnded);
            hooks.RegisterHook(onCharacterCreated);
            hooks.RegisterHook(onCprSuccess);
            hooks.RegisterHook(onCprFailed);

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
        Guard.Run("descarregar", () => Runtime.Round?.EndAll("NtcsBotAi descarregado"));
        Guard.Run("descarregar", Unloader.RemoveOurObjectives);
        Guard.Run("descarregar", () =>
        {
            if (onPreUpdate is not null) hooks?.DeregisterHook(onPreUpdate);
            if (onRoundStarted is not null) hooks?.DeregisterHook(onRoundStarted);
            if (onRoundEnded is not null) hooks?.DeregisterHook(onRoundEnded);
            if (onCharacterCreated is not null) hooks?.DeregisterHook(onCharacterCreated);
            if (onCprSuccess is not null) hooks?.DeregisterHook(onCprSuccess);
            if (onCprFailed is not null) hooks?.DeregisterHook(onCprFailed);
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
        onRoundEnded = null;
        onCharacterCreated = null;
        onCprSuccess = null;
        onCprFailed = null;
        preUpdate = null;
    }

    // Uma rodada nova encerra a anterior: no servidor o RoundEnded pode não chegar.
    private static void OnRoundStarted()
    {
        if (Runtime.IsMultiplayerClient) return;
        Runtime.Round?.EndAll("nova rodada");
        if (Runtime.Catalog is null || Runtime.Profile is null) return;
        // Os IDs de personagem se repetem entre rodadas: a física presa da rodada anterior é devolvida antes.
        FullPhysics.ReleaseAll();
        Runtime.Round = new RoundCoordinator(Runtime.Catalog);
        if (Readiness.PackageEnabled(Runtime.Profile.ContentPackageName, out var version) && !Runtime.Profile.SupportedVersions.Contains(version ?? ""))
            Log.Warn("perfil", $"{Runtime.Profile.ContentPackageName} {version} não testado; versões suportadas: {string.Join(", ", Runtime.Profile.SupportedVersions)}");
        Runtime.Probe?.RetryIfHeuristic();
        // Sempre de novo: o NT pode ter sido recarregado num assembly novo entre as rodadas.
        Runtime.Surgery?.Discover();
    }

    private static void OnCpr(HumanoidAnimController anim, Character target, bool success)
    {
        if (!Runtime.IsMultiplayerClient) Runtime.Round?.OnCpr(anim.Character, target, success);
    }

    private static void OnRoundEnded()
    {
        Runtime.Round?.EndAll("fim da rodada");
        Runtime.Round = null;
    }

    // Roda a cada quadro: sem alocação.
    private void PreUpdate()
    {
        if (Runtime.IsMultiplayerClient) return;
        Runtime.Round?.Tick();
        if (Runtime.Probe?.Mode != ProbeModes.Heuristic && Runtime.Surgery?.Available != false) return;
        var now = Runtime.RealTime;
        if (now < nextProbeRetry) return;
        nextProbeRetry = now + ProbeRetrySeconds;
        Runtime.Probe?.RetryIfHeuristic();
        Runtime.Surgery?.RetryIfUnavailable();
    }
}
