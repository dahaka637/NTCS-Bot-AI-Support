using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Estado do plugin. Escopo do plugin: zerado em <see cref="Reset"/> no Dispose (05 §1.6).</summary>
internal static class Runtime
{
    /// <summary>Liga só depois da composição completa; desliga ao degradar ou descarregar.</summary>
    internal static bool Enabled;

    internal static string? DegradedReason;

    internal static bool Degraded => DegradedReason is not null;

    /// <summary>Objetivos de resgate criados pela factory desde o carregamento.</summary>
    internal static int FactoryHits;

    /// <summary>Nomes dos bots que receberam o objetivo do NtcsBotAi, para o <c>ntcsbotai status</c>.</summary>
    internal static readonly HashSet<string> InjectedBots = [];

    internal static IMedicalRuntimeProbe? Probe;

    /// <summary>Ferramentas do kit cirúrgico pela rotina dos botões do NT; indisponível desliga a cirurgia.</summary>
    internal static NtSurgeryPort? Surgery;

    /// <summary>Perfil médico ativo, o inspetor de itens dele e o catálogo dos pacotes (montados na raiz de composição).</summary>
    internal static IMedicalProfile? Profile;

    internal static IItemInspector? Inspector;

    internal static Catalog? Catalog;

    /// <summary>Opções da política, vindas das configurações.</summary>
    internal static NtcsBotAiOptions Options => Settings.Options;

    /// <summary>Composto, não degradado e ligado nas configurações: só assim os bots atendem.</summary>
    internal static bool Active => Enabled && Settings.Enabled;

    /// <summary>Fatos da rodada em andamento; <c>null</c> fora de rodada.</summary>
    internal static RoundCoordinator? Round;

    /// <summary><c>ntcsbotai debug nt-silent</c>: o Verify ignora as evidências, para exercitar a vivacidade.</summary>
    internal static bool DebugNtSilent;

    /// <summary>Tempo real monotônico em segundos; não pausa com o jogo. Usado pelo Guard e pelo Log.</summary>
    internal static double RealTime => Environment.TickCount64 / 1000.0;

    /// <summary>Num cliente multiplayer o NtcsBotAi não age: o servidor é a autoridade (ADR-0010).</summary>
    internal static bool IsMultiplayerClient => GameMain.NetworkMember is { IsClient: true };

    /// <summary>Desliga o NtcsBotAi e registra o motivo; só a primeira chamada vale.</summary>
    internal static void Degrade(string reason)
    {
        if (Degraded) return;
        Enabled = false;
        DegradedReason = reason;
        Log.Warn("degradado", $"modo degradado: {reason}");
    }

    internal static void Reset()
    {
        Enabled = false;
        DegradedReason = null;
        FactoryHits = 0;
        InjectedBots.Clear();
        Probe = null;
        Surgery = null;
        Profile = null;
        Inspector = null;
        Catalog = null;
        Round = null;
        DebugNtSilent = false;
        Speech.Reset();
        FullPhysics.ReleaseAll();
    }
}
