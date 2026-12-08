namespace NtcsBotAi.Core;

/// <summary>
/// Deixa passar no máximo um evento por chave a cada intervalo e conta os contidos.
/// O log do plugin o usa por área (05 §3). Tempo em segundos, sempre por parâmetro.
/// </summary>
public sealed class Throttle(double intervalSeconds)
{
    private readonly Dictionary<string, (double LastPassed, int Suppressed)> keys = new();

    /// <summary>
    /// Verdadeiro se o evento da chave pode sair agora. <paramref name="suppressed"/> diz quantos foram contidos
    /// desde o último que saiu.
    /// </summary>
    public bool TryPass(string key, double now, out int suppressed)
    {
        if (keys.TryGetValue(key, out var state) && now - state.LastPassed < intervalSeconds)
        {
            keys[key] = (state.LastPassed, state.Suppressed + 1);
            suppressed = 0;
            return false;
        }
        suppressed = state.Suppressed;
        keys[key] = (now, 0);
        return true;
    }
}
