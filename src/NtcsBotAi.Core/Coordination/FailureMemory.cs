namespace NtcsBotAi.Core;

public enum FailureKind { UnreachablePatient, UnreachableItem, ExpiredAssignment, NothingActionable, FailedProcedure }

/// <summary>Chave de uma falha lembrada: o tipo e os ids (e, se preciso, um nome) que lhe dão escopo.</summary>
public readonly record struct FailureKey(FailureKind Kind, int A, int B, string? Tag = null);

/// <summary>
/// Falhas lembradas por um tempo, com escopo (02 §6.5). Falhas de intervenção não ficam aqui:
/// o backoff delas vem do histórico de doses.
/// </summary>
public sealed class FailureMemory
{
    /// <summary>Validade usada para as falhas de alcance e de expiração.</summary>
    public const double TtlSeconds = 30;

    /// <summary>Validade de um veto passageiro (paciente fugindo ou em combate, hostil por perto): logo vale tentar de novo.</summary>
    public const double TransientTtlSeconds = 5;

    /// <summary>Espera antes de o médico reavaliar um paciente em que não havia nada acionável.</summary>
    public const double NothingActionableTtlSeconds = 10;

    /// <summary>Procedimento que fechou sem curar ou não pôde seguir: não recomeça no mesmo paciente por este tempo.</summary>
    public const double ProcedureTtlSeconds = 120;

    /// <summary>Até o fim da rodada (a memória é da rodada): para o que repetir não muda, como o mod não curar por um caminho.</summary>
    public const double ForTheRound = double.PositiveInfinity;

    private readonly Dictionary<FailureKey, double> expiresAt = new();

    /// <summary>O médico não alcança o paciente: lido pelo alvo do objetivo e pelo despacho (exclui a dupla).</summary>
    public static FailureKey Unreachable(int medicId, int patientId) => new(FailureKind.UnreachablePatient, medicId, patientId);

    /// <summary>O médico não alcança o item: o item some das opções só daquele médico.</summary>
    public static FailureKey UnreachableItem(int medicId, int itemEntityId) => new(FailureKind.UnreachableItem, medicId, itemEntityId);

    /// <summary>A dupla expirou por "sem progresso", "graça vencida" ou "teto": o despacho a penaliza.</summary>
    public static FailureKey Expired(int medicId, int patientId) => new(FailureKind.ExpiredAssignment, medicId, patientId);

    /// <summary>
    /// O médico chegou e não havia nada que ele pudesse fazer (sem item, bloqueios): o despacho exclui a dupla por um tempo,
    /// em vez de reabrir o atendimento a cada segundo.
    /// </summary>
    public static FailureKey NothingActionable(int medicId, int patientId) => new(FailureKind.NothingActionable, medicId, patientId);

    /// <summary>O procedimento falhou no paciente (B), com qualquer cirurgião: a seleção o recusa por um tempo.</summary>
    public static FailureKey FailedProcedure(int patientId, string procedureId) => new(FailureKind.FailedProcedure, 0, patientId, procedureId);

    public void Remember(FailureKey key, double now, double ttlSeconds) => expiresAt[key] = now + ttlSeconds;

    public bool Has(FailureKey key, double now)
    {
        if (!expiresAt.TryGetValue(key, out var until)) return false;
        if (now < until) return true;
        expiresAt.Remove(key);
        return false;
    }

    public void Forget(FailureKey key) => expiresAt.Remove(key);

    /// <summary>Esquece as falhas de um tipo para um paciente (B), de todos os médicos: o paciente mudou.</summary>
    public void ForgetPatient(FailureKind kind, int patientId)
    {
        foreach (var key in expiresAt.Keys.Where(k => k.Kind == kind && k.B == patientId).ToList()) expiresAt.Remove(key);
    }
}
