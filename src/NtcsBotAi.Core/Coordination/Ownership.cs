namespace NtcsBotAi.Core;

/// <summary>
/// Posse de pacientes: no máximo um médico por paciente, com mandato que expira (02 §6.1).
/// Tempo em segundos de jogo, sempre por parâmetro.
/// </summary>
public sealed class Ownership
{
    /// <summary>Ativo sem marco novo por mais que isto → "sem progresso".</summary>
    public const double ProgressTimeoutSeconds = 20;

    /// <summary>Suspenso por mais que isto → "graça vencida" (prazo absoluto).</summary>
    public const double SuspendGraceSeconds = 10;

    /// <summary>Mandato sem tentativa <c>Triggered</c> por mais que isto → "teto".</summary>
    public const double TenureWithoutTriggerSeconds = 60;

    private sealed class Mandate(AssignmentKey key, double now)
    {
        public AssignmentKey Key { get; } = key;
        public bool Suspended;
        public double LastProgress = now;
        public double SuspendedAt;
        public double TenureStart = now;
        public readonly HashSet<string> Milestones = [];
    }

    private readonly Dictionary<int, Mandate> byPatient = new();

    /// <summary>
    /// Falha se outro médico for o dono. Se a dupla já for dona (reconstrução do objetivo), devolve verdadeiro
    /// e preserva o mandato e os marcos.
    /// </summary>
    public bool TryAcquire(AssignmentKey key, double now)
    {
        if (byPatient.TryGetValue(key.PatientId, out var mandate)) return mandate.Key == key;
        byPatient[key.PatientId] = new Mandate(key, now);
        return true;
    }

    /// <summary>Renova o progresso só com marco novo neste mandato; ignorado se suspenso.</summary>
    public void ReportProgress(AssignmentKey key, string milestone, double now)
    {
        if (Active(key) is { } mandate && mandate.Milestones.Add(milestone)) mandate.LastProgress = now;
    }

    /// <summary>Uma tentativa <c>Triggered</c> renova o progresso e o teto do mandato.</summary>
    public void ReportTriggered(AssignmentKey key, double now)
    {
        if (Active(key) is not { } mandate) return;
        mandate.LastProgress = now;
        mandate.TenureStart = now;
    }

    /// <summary>Espera legítima do dono (jogador olhando a cirurgia, anestesia agindo): renova o progresso e o teto.</summary>
    public void KeepAlive(AssignmentKey key, double now)
    {
        if (Active(key) is not { } mandate) return;
        mandate.LastProgress = now;
        mandate.TenureStart = now;
    }

    public void Suspend(AssignmentKey key, double now)
    {
        if (Active(key) is not { } mandate) return;
        mandate.Suspended = true;
        mandate.SuspendedAt = now;
    }

    /// <summary>Volta a ativo; o relógio de progresso recomeça.</summary>
    public void Resume(AssignmentKey key, double now)
    {
        if (!IsOwner(key)) return;
        var mandate = byPatient[key.PatientId];
        if (!mandate.Suspended) return;
        mandate.Suspended = false;
        mandate.LastProgress = now;
    }

    public void Release(AssignmentKey key)
    {
        if (IsOwner(key)) byPatient.Remove(key.PatientId);
    }

    public bool IsOwner(AssignmentKey key) => byPatient.TryGetValue(key.PatientId, out var mandate) && mandate.Key == key;

    /// <summary>Mandatos atuais (para diagnóstico).</summary>
    public IEnumerable<(AssignmentKey Key, bool Suspended)> Mandates => byPatient.Values.Select(m => (m.Key, m.Suspended));

    /// <summary>Id do médico dono do paciente, ou <c>null</c>.</summary>
    public int? OwnerOf(int patientId) => byPatient.TryGetValue(patientId, out var mandate) ? mandate.Key.MedicId : null;

    /// <summary>
    /// Libera os mandatos vencidos e devolve cada um com o motivo de maior precedência:
    /// "incapaz" → "sem progresso" → "graça vencida" → "teto" → "concluído".
    /// </summary>
    public IReadOnlyList<(AssignmentKey Key, string Reason)> Expire(double now, Func<int, bool> medicCanAct, Func<AssignmentKey, bool> stillNeeded)
    {
        var expired = new List<(AssignmentKey, string)>();
        foreach (var mandate in byPatient.Values)
        {
            var reason =
                !medicCanAct(mandate.Key.MedicId) ? "incapaz" :
                !mandate.Suspended && now - mandate.LastProgress > ProgressTimeoutSeconds ? "sem progresso" :
                mandate.Suspended && now - mandate.SuspendedAt > SuspendGraceSeconds ? "graça vencida" :
                now - mandate.TenureStart > TenureWithoutTriggerSeconds ? "teto" :
                !stillNeeded(mandate.Key) ? "concluído" :
                null;
            if (reason is not null) expired.Add((mandate.Key, reason));
        }
        foreach (var (key, _) in expired) byPatient.Remove(key.PatientId);
        return expired;
    }

    private Mandate? Active(AssignmentKey key) =>
        byPatient.TryGetValue(key.PatientId, out var mandate) && mandate.Key == key && !mandate.Suspended ? mandate : null;
}
