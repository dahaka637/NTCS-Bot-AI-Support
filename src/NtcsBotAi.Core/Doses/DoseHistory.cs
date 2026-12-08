namespace NtcsBotAi.Core;

/// <summary>
/// Histórico de doses por paciente (ADR-0007): impede dose dupla, inclusive quando não se sabe se a anterior pegou,
/// e conta falhas recentes e incertezas seguidas (vivacidade do mod).
/// </summary>
public sealed class DoseHistory
{
    /// <summary>Uma incerteza protege por pelo menos isto, mesmo sem entrega nem nova dose.</summary>
    private const double MinUncertainLockSeconds = 30;

    private readonly List<Attempt> attempts = [];
    private long nextId = 1;

    /// <summary>Registra a tentativa imediatamente antes de aplicar.</summary>
    public Attempt Record(int patientId, int medicId, string interventionId, BodySite site, float deliverySeconds, float updateIntervalSeconds, double now)
    {
        var attempt = new Attempt
        {
            Id = nextId++, PatientId = patientId, MedicId = medicId, InterventionId = interventionId, Site = site,
            DeliverySeconds = deliverySeconds, UpdateIntervalSeconds = updateIntervalSeconds, RecordedAt = now,
        };
        attempts.Add(attempt);
        return attempt;
    }

    /// <summary>A evidência confirmou a execução; a exposição dura a entrega mais um ciclo do mod.</summary>
    public void MarkTriggered(long id, double now)
    {
        if (Find(id) is not { } attempt) return;
        attempt.State = ExecutionState.Triggered;
        attempt.TriggeredAt = now;
        attempt.DeliveryEndsAt = now + attempt.DeliverySeconds + attempt.UpdateIntervalSeconds;
    }

    public void MarkFailed(long id, double now)
    {
        if (Find(id) is { } attempt) attempt.State = ExecutionState.ExecutionFailed;
    }

    /// <summary>Tentativas ainda sem evidência depois do prazo viram incertas.</summary>
    public ExecutionState? StateOf(long id) => Find(id)?.State;

    public void ExpireUnresolved(double now, float executionBoundSeconds)
    {
        foreach (var attempt in attempts)
            if (attempt.State == ExecutionState.Recorded && now - attempt.RecordedAt > executionBoundSeconds)
                attempt.State = ExecutionState.Uncertain;
    }

    /// <summary>Uma dose da intervenção ainda pode estar agindo no paciente (registrada sem resposta, ou em entrega).</summary>
    public bool ExposurePending(int patientId, string interventionId, double now) =>
        attempts.Any(a => a.PatientId == patientId && a.InterventionId == interventionId && Pending(a, now));

    /// <summary>
    /// Bloqueia nova dose no local: exposição pendente, confirmada dentro da janela de nova dose, ou incerta até
    /// RecordedAt + max(redose, entrega + 2 ciclos do mod, 30 s). Hora do gatilho desconhecida nunca remove a proteção.
    /// </summary>
    public bool IsLockedOut(int patientId, string interventionId, BodySite site, float redoseSeconds, double now) =>
        attempts.Any(a => a.PatientId == patientId && a.InterventionId == interventionId && a.Site == site && (
            Pending(a, now)
            || a.State == ExecutionState.Triggered && now - a.TriggeredAt < redoseSeconds
            || a.State == ExecutionState.Uncertain
                && now < a.RecordedAt + Math.Max(Math.Max(redoseSeconds, a.DeliverySeconds + 2 * a.UpdateIntervalSeconds), MinUncertainLockSeconds)));

    public int RecentFailures(int patientId, string interventionId, BodySite site, double now, double window) =>
        attempts.Count(a => a.PatientId == patientId && a.InterventionId == interventionId && a.Site == site
            && a.State == ExecutionState.ExecutionFailed && now - a.RecordedAt <= window);

    public IReadOnlyList<Attempt> For(int patientId) => attempts.Where(a => a.PatientId == patientId).ToList();

    /// <summary>
    /// Pacientes distintos na sequência mais recente de tentativas incertas, contando só as intervenções aceitas pelo
    /// filtro (as que dependem do handler do mod). Uma resposta do mod (confirmação ou falha) zera a sequência.
    /// </summary>
    public int ConsecutiveUncertainPatients(Func<string, bool> countsForLiveness)
    {
        var patients = new HashSet<int>();
        for (var i = attempts.Count - 1; i >= 0; i--)
        {
            var attempt = attempts[i];
            if (!countsForLiveness(attempt.InterventionId) || attempt.State == ExecutionState.Recorded) continue;
            if (attempt.State != ExecutionState.Uncertain) break;
            patients.Add(attempt.PatientId);
        }
        return patients.Count;
    }

    private Attempt? Find(long id) => attempts.Find(a => a.Id == id);

    private static bool Pending(Attempt a, double now) =>
        a.State == ExecutionState.Recorded || a.State == ExecutionState.Triggered && now < a.DeliveryEndsAt;
}
