namespace BotMedic.Core;

public enum FailureKind { UnreachablePatient, UnreachableItem, ExpiredAssignment }

/// <summary>Chave de uma falha lembrada: o tipo e os dois ids que lhe dão escopo.</summary>
public readonly record struct FailureKey(FailureKind Kind, int A, int B);

/// <summary>
/// Falhas lembradas por um tempo, com escopo (02 §6.5). Falhas de intervenção não ficam aqui:
/// o backoff delas vem do histórico de doses.
/// </summary>
public sealed class FailureMemory
{
    /// <summary>Validade usada para os três tipos de falha.</summary>
    public const double TtlSeconds = 30;

    private readonly Dictionary<FailureKey, double> expiresAt = new();

    /// <summary>O médico não alcança o paciente: lido pelo alvo do objetivo e pelo despacho (exclui a dupla).</summary>
    public static FailureKey Unreachable(int medicId, int patientId) => new(FailureKind.UnreachablePatient, medicId, patientId);

    /// <summary>O médico não alcança o item: o item some das opções só daquele médico.</summary>
    public static FailureKey UnreachableItem(int medicId, int itemEntityId) => new(FailureKind.UnreachableItem, medicId, itemEntityId);

    /// <summary>A dupla expirou por "sem progresso", "graça vencida" ou "teto": o despacho a penaliza.</summary>
    public static FailureKey Expired(int medicId, int patientId) => new(FailureKind.ExpiredAssignment, medicId, patientId);

    public void Remember(FailureKey key, double now, double ttlSeconds) => expiresAt[key] = now + ttlSeconds;

    public bool Has(FailureKey key, double now)
    {
        if (!expiresAt.TryGetValue(key, out var until)) return false;
        if (now < until) return true;
        expiresAt.Remove(key);
        return false;
    }

    public void Forget(FailureKey key) => expiresAt.Remove(key);
}
