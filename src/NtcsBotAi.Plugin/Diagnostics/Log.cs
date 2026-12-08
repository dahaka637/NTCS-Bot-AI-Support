using Barotrauma.Plugins;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>
/// Log no console do jogo, no formato <c>[área] mensagem</c> (o jogo antepõe <c>[NtcsBotAi] [NtcsBotAi]</c>).
/// No máximo uma mensagem por área a cada 5 s; a seguinte informa quantas foram contidas (05 §3).
/// </summary>
internal static class Log
{
    private const double AreaIntervalSeconds = 5;

    private static IDebugConsole? console;
    private static Throttle throttle = new(AreaIntervalSeconds);

    internal static void Attach(IDebugConsole debugConsole) => console = debugConsole;

    internal static void Detach()
    {
        console = null;
        throttle = new(AreaIntervalSeconds);
    }

    internal static void Info(string area, string message) => Write(area, message, null);

    internal static void Warn(string area, string message) => Write(area, message, Color.Orange);

    internal static void Error(string area, string message, Exception? ex = null) =>
        Write(area, ex is null ? message : $"{message}: {ex.GetType().Name}: {ex.Message}", Color.Red);

    private static void Write(string area, string message, Color? color)
    {
        if (console is null || !throttle.TryPass(area, Runtime.RealTime, out var suppressed)) return;
        console.NewMessage(suppressed > 0 ? $"[{area}] {message} (+{suppressed} contidas)" : $"[{area}] {message}", color);
    }
}
