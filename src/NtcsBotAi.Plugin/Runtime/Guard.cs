using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// Protege todo ponto de entrada chamado pelo jogo: captura, registra e conta as exceções.
/// Mais de 20 exceções em 60 s degradam o NtcsBotAi (02 §9).
/// </summary>
internal static class Guard
{
    private const int BreakerLimit = 20;
    private const double BreakerWindowSeconds = 60;

    private static CircuitBreaker breaker = new(BreakerLimit, BreakerWindowSeconds);

    internal static void Run(string where, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            OnException(where, ex);
        }
    }

    internal static T Run<T>(string where, Func<T> func, T fallback)
    {
        try
        {
            return func();
        }
        catch (Exception ex)
        {
            OnException(where, ex);
            return fallback;
        }
    }

    internal static void Reset() => breaker = new(BreakerLimit, BreakerWindowSeconds);

    private static void OnException(string where, Exception ex)
    {
        // O log é limitado por área; a contagem do disjuntor não.
        Log.Error(where, "exceção capturada", ex);
        if (breaker.RecordFailure(Runtime.RealTime))
            Runtime.Degrade($"mais de {BreakerLimit} exceções em {BreakerWindowSeconds} s (a última em \"{where}\")");
    }
}
