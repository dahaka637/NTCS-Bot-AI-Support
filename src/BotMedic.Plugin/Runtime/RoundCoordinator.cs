using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Fatos compartilhados de uma rodada (ADR-0003): posse, reservas, falhas, sessões e trace.
/// Cada bot executa o próprio atendimento; o coordenador só guarda os fatos e expira mandatos.
/// </summary>
internal sealed class RoundCoordinator
{
    private const double ExpireIntervalSeconds = 0.25;

    /// <summary>Temporário até a Task 11 (avaliação clínica): sangramento num membro a partir disto.</summary>
    private const float NeedsCareBleeding = 5;

    private static readonly Identifier Bleeding = "bleeding".ToIdentifier();

    private readonly Dictionary<AssignmentKey, TreatmentSession> sessions = new();
    private readonly Dictionary<int, double> spawnTimes = new();
    private readonly Func<int, bool> canAct = CanAct;
    private readonly Func<AssignmentKey, bool> stillNeeded = StillNeeded;
    private double nextExpire;

    /// <summary>Registra também quem já existe: no servidor os bots nascem antes do RoundStarted.</summary>
    internal RoundCoordinator()
    {
        foreach (var character in Character.CharacterList) OnCharacterCreated(character);
    }

    /// <summary>Tempo de jogo em segundos (pausa com o jogo).</summary>
    internal static double Now => Timing.TotalTime;

    internal Ownership Ownership { get; } = new();
    internal Reservations Reservations { get; } = new();
    internal FailureMemory Failures { get; } = new();
    internal Trace Trace { get; } = new();
    internal IReadOnlyDictionary<int, double> SpawnTimes => spawnTimes;
    internal IEnumerable<TreatmentSession> Sessions => sessions.Values;

    /// <summary>
    /// Cria ou reanexa a sessão da dupla e incrementa a geração (a instância anterior perde a autoridade).
    /// <c>Reattached</c> é verdadeiro só se a sessão ainda estava aberta (reconstrução do objetivo).
    /// </summary>
    internal (TreatmentSession Session, int Generation, bool Reattached) Attach(AssignmentKey key)
    {
        var reattached = sessions.TryGetValue(key, out var session) && session.Outcome is null;
        if (session is null) sessions[key] = session = new TreatmentSession(key);
        else if (!reattached) session.Restart();
        return (session, ++session.Generation, reattached);
    }

    internal bool IsCurrent(AssignmentKey key, int generation) =>
        sessions.TryGetValue(key, out var session) && session.Generation == generation && session.Outcome is null;

    /// <summary>Encerra a sessão; sem efeito se a geração não for a atual.</summary>
    internal void EndSession(AssignmentKey key, int generation, SessionOutcome outcome)
    {
        if (!IsCurrent(key, generation)) return;
        Close(sessions[key], outcome);
        Ownership.Release(key);
    }

    /// <summary>Encerra todas as sessões abertas (fim da rodada, nova rodada ou descarregamento).</summary>
    internal void EndAll(string reason)
    {
        foreach (var session in sessions.Values)
        {
            if (session.Outcome is not null) continue;
            Close(session, new SessionOutcome(OutcomeKind.Cancelled, reason));
            Ownership.Release(session.Key);
        }
    }

    internal void Tick()
    {
        var now = Now;
        if (now < nextExpire) return;
        nextExpire = now + ExpireIntervalSeconds;
        foreach (var (key, reason) in Ownership.Expire(now, canAct, stillNeeded))
        {
            if (reason is "sem progresso" or "graça vencida" or "teto")
                Failures.Remember(FailureMemory.Expired(key.MedicId, key.PatientId), now, FailureMemory.TtlSeconds);
            if (sessions.TryGetValue(key, out var session) && session.Outcome is null)
                Close(session, PatientGone(key.PatientId) ? new SessionOutcome(OutcomeKind.Cancelled, "paciente morto")
                    : new SessionOutcome(reason == "concluído" ? OutcomeKind.Completed : OutcomeKind.Cancelled, reason));
        }
    }

    internal void OnCharacterCreated(Character character) => spawnTimes.TryAdd(character.ID, Now);

    /// <summary>Temporário até a Task 11: sangramento de pelo menos 5 em algum membro.</summary>
    internal static bool NeedsCare(Character patient) =>
        !patient.IsDead && patient.CharacterHealth.GetAllAfflictions(a => a.Identifier == Bleeding && a.Strength >= NeedsCareBleeding).Any();

    private static bool CanAct(int medicId) =>
        Entity.FindEntityByID((ushort)medicId) is Character { IsDead: false, IsUnconscious: false, IsIncapacitated: false } medic && medic.Stun <= 0;

    private static bool PatientGone(int patientId) =>
        Entity.FindEntityByID((ushort)patientId) is not Character { Removed: false, IsDead: false };

    private static bool StillNeeded(AssignmentKey key) =>
        Entity.FindEntityByID((ushort)key.PatientId) is Character { Removed: false } patient && NeedsCare(patient);

    private void Close(TreatmentSession session, SessionOutcome outcome)
    {
        session.Outcome = outcome;
        Reservations.ReleaseAll(session.Key);
        if (Entity.FindEntityByID((ushort)session.Key.MedicId) is Character medic && medic.SelectedCharacter?.ID == session.Key.PatientId)
            medic.DeselectCharacter();
        Trace.Add(session.Key.MedicId, session.Key.PatientId, $"{outcome.Kind}: {outcome.Reason}");
    }
}
