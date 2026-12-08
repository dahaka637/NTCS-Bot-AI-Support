namespace NtcsBotAi.Core;

/// <summary>
/// Conta falhas numa janela deslizante e dispara quando o total passa do limite.
/// O <see cref="Guard"/> do plugin o usa para degradar o mod (02 §9). Tempo em segundos, sempre por parâmetro.
/// </summary>
public sealed class CircuitBreaker(int limit, double windowSeconds)
{
    private readonly Queue<double> failures = new();

    /// <summary>Registra uma falha no instante <paramref name="now"/>. Devolve verdadeiro se as falhas na janela passaram de <c>limit</c>.</summary>
    public bool RecordFailure(double now)
    {
        failures.Enqueue(now);
        while (failures.Count > 0 && now - failures.Peek() >= windowSeconds) failures.Dequeue();
        return failures.Count > limit;
    }
}
