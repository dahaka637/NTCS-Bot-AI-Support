using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Fatos compartilhados de uma rodada (ADR-0003): quadro de pacientes, posse, reservas, falhas, doses, sessões e trace.
/// Cada bot executa o próprio atendimento; o coordenador só guarda os fatos, lê pacientes e expira mandatos.
/// </summary>
internal sealed class RoundCoordinator
{
    private const double ExpireIntervalSeconds = 0.25;
    private const double DispatchIntervalSeconds = 1;

    /// <summary>Percepção em fatias (NFR-06): até 4 pacientes por quadro, cada um no máximo a cada 0,5 s.</summary>
    private const int RefreshPerFrame = 4;
    private const double RefreshIntervalSeconds = 0.5;

    /// <summary>Sem evidência depois de max(4 s, 2 ciclos do mod), a tentativa vira incerta.</summary>
    private const float MinExecutionBoundSeconds = 4;

    /// <summary>Incertezas seguidas em pacientes distintos que declaram o mod "sem resposta".</summary>
    private const int LivenessThreshold = 3;

    private readonly Dictionary<AssignmentKey, TreatmentSession> sessions = new();
    private readonly Dictionary<int, double> spawnTimes = new();
    private readonly Dictionary<int, (PatientSnapshot Snapshot, Assessment Assessment)> board = new();
    private readonly Queue<int> refreshRequests = new();
    private readonly Dictionary<int, double> lastArrestAt = new();
    private readonly Func<int, bool> canAct = CanAct;
    private readonly Func<AssignmentKey, bool> stillNeeded;
    private readonly Func<string, bool> usesProfileHandler;
    private Dictionary<int, int> assignments = new();
    private double nextExpire;
    private double nextDispatch;
    private bool switchedOff;
    private int scanIndex;

    /// <summary>Valida o catálogo contra o conteúdo instalado e registra quem já existe (no servidor os bots nascem antes do RoundStarted).</summary>
    internal RoundCoordinator(Catalog catalog)
    {
        stillNeeded = StillNeeded;
        ActiveCatalog = catalog.Validate(a => AfflictionPrefab.Prefabs.ContainsKey(a.ToIdentifier()), i => ItemPrefab.Prefabs.ContainsKey(i.ToIdentifier()), out var report);
        usesProfileHandler = id => ActiveCatalog.Find(id)?.UsesProfileHandler == true;
        Report = report;
        if (report.DisabledConditions.Count + report.DisabledInterventions.Count > 0)
            Log.Warn("catálogo", $"desativadas por conteúdo ausente: {string.Join(", ", report.DisabledConditions.Concat(report.DisabledInterventions))}");
        ItemIds = ActiveCatalog.Interventions.SelectMany(i => i.ItemIds).ToHashSet();
        foreach (var character in Character.CharacterList) OnCharacterCreated(character);
    }

    /// <summary>Tempo de jogo em segundos (pausa com o jogo).</summary>
    internal static double Now => Timing.TotalTime;

    internal Catalog ActiveCatalog { get; private set; }
    internal ValidationReport Report { get; }

    /// <summary>Itens que alguma intervenção ativa usa.</summary>
    internal IReadOnlySet<string> ItemIds { get; }

    /// <summary>O mod médico deixou de responder: as intervenções que dependem do handler dele saíram do catálogo ativo.</summary>
    internal bool ModUnresponsive { get; private set; }

    internal Ownership Ownership { get; } = new();
    internal Reservations Reservations { get; } = new();
    internal FailureMemory Failures { get; } = new();
    internal DoseHistory Doses { get; } = new();
    internal Trace Trace { get; } = new();
    internal IReadOnlyDictionary<int, double> SpawnTimes => spawnTimes;
    internal IEnumerable<TreatmentSession> Sessions => sessions.Values;

    /// <summary>Última seleção feita para cada paciente, para o <c>botmedic patient</c>.</summary>
    internal Dictionary<int, Selection> LastSelection { get; } = new();

    /// <summary>Último aviso de escalonamento por paciente (cooldown de 120 s).</summary>
    internal Dictionary<int, double> LastEscalation { get; } = new();

    internal Assessment? AssessmentOf(int patientId) => board.TryGetValue(patientId, out var entry) ? entry.Assessment : null;

    internal PatientSnapshot? SnapshotOf(int patientId) => board.TryGetValue(patientId, out var entry) ? entry.Snapshot : null;

    /// <summary>Médico atribuído ao paciente pelo último despacho, ou <c>null</c>.</summary>
    internal int? AssignedMedic(int patientId) => assignments.TryGetValue(patientId, out var medic) ? medic : null;

    internal IReadOnlyDictionary<int, int> Assignments => assignments;

    /// <summary>O paciente entra na próxima fatia de leitura, à frente dos demais.</summary>
    internal void RequestRefresh(int patientId) => refreshRequests.Enqueue(patientId);

    /// <summary>O paciente precisa de atendimento segundo a última avaliação.</summary>
    internal bool NeedsCare(Character patient) => !patient.IsDead && AssessmentOf(patient.ID) is { Category: not TriageCategory.None };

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

    /// <summary>Roda a cada quadro: lê pacientes em fatias; a cada 0,25 s expira mandatos, doses sem evidência e checa a vivacidade.</summary>
    internal void Tick()
    {
        // Desligado nas configurações: larga os atendimentos uma vez e para de ler e despachar até religar.
        if (!Settings.Enabled)
        {
            if (!switchedOff) EndAll("BotMedic desligado nas configurações");
            switchedOff = true;
            return;
        }
        switchedOff = false;
        var now = Now;
        RefreshSlice(now);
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
        Doses.ExpireUnresolved(now, ExecutionBoundSeconds);
        CheckLiveness();
        if (now < nextDispatch) return;
        nextDispatch = now + DispatchIntervalSeconds;
        Dispatch(now);
    }

    /// <summary>
    /// Despacho a 1 Hz (02 §6.5). Quando um paciente troca de médico, a posse antiga é liberada e os dois médicos
    /// reavaliam os alvos na hora.
    /// </summary>
    private void Dispatch(double now)
    {
        var patients = new List<PatientSlot>();
        foreach (var (id, entry) in board)
        {
            if (entry.Assessment.Category == TriageCategory.None || Entity.FindEntityByID((ushort)id) is not Character { IsDead: false, Removed: false } patient) continue;
            var owner = Ownership.OwnerOf(id);
            var applying = owner is { } o && sessions.TryGetValue(new AssignmentKey(o, id), out var s) && s.Outcome is null && s.Step is SessionStep.Apply or SessionStep.Verify;
            patients.Add(new PatientSlot(id, entry.Assessment.MaxThreat, entry.Assessment.Category, patient.WorldPosition.X, patient.WorldPosition.Y, owner, applying));
        }

        var helpers = new List<HelperSlot>();
        foreach (var character in Character.CharacterList)
        {
            if (character.IsDead || character.Removed || character.AIController is not HumanAIController ai || !RescueObjectives(ai).Any()) continue;
            var mandate = DutyReader.Mandate(character, ai.ObjectiveManager);
            if (mandate != Mandate.None)
                helpers.Add(new HelperSlot(character.ID, character.WorldPosition.X, character.WorldPosition.Y, DutyReader.MedicalSkillOf(character), mandate, CanAct(character.ID)));
        }

        var next = Dispatcher.Assign(patients, helpers,
            (medic, patient) => Failures.Has(FailureMemory.Unreachable(medic, patient), now) || !Runtime.Options.SelfCare && medic == patient,
            (medic, patient) => Failures.Has(FailureMemory.Expired(medic, patient), now) ? Dispatcher.ExpiredPenaltyUnits : 0);

        foreach (var (patient, medic) in next)
        {
            if (assignments.TryGetValue(patient, out var previous) && previous == medic) continue;
            if (Ownership.OwnerOf(patient) is { } owner && owner != medic) Ownership.Release(new AssignmentKey(owner, patient));
            RefreshTargets(medic);
            if (assignments.TryGetValue(patient, out previous)) RefreshTargets(previous);
            Trace.Add(medic, patient, "atribuído pelo despacho");
        }
        assignments = new Dictionary<int, int>(next);
    }

    private static IEnumerable<MedicRescueAllObjective> RescueObjectives(HumanAIController ai) =>
        ai.ObjectiveManager.Objectives.Concat(ai.ObjectiveManager.CurrentOrders.Select(o => o.Objective)).OfType<MedicRescueAllObjective>();

    private static void RefreshTargets(int medicId)
    {
        if (Entity.FindEntityByID((ushort)medicId) is Character { AIController: HumanAIController ai })
            foreach (var rescue in RescueObjectives(ai)) rescue.RefreshTargets();
    }

    /// <summary>Prazo para a evidência de uma aplicação: max(4 s, 2 ciclos do mod).</summary>
    internal static float ExecutionBoundSeconds => Math.Max(MinExecutionBoundSeconds, 2 * (Runtime.Probe?.UpdateIntervalSeconds ?? 2));

    internal void OnCharacterCreated(Character character) => spawnTimes.TryAdd(character.ID, Now);

    /// <summary>Bomba de RCP do jogo: marco de progresso novo; o sucesso também renova o teto do mandato.</summary>
    internal void OnCpr(Character medic, Character patient, bool success)
    {
        var key = new AssignmentKey(medic.ID, patient.ID);
        if (!sessions.TryGetValue(key, out var session) || session.Outcome is not null) return;
        var now = Now;
        Ownership.ReportProgress(key, $"cpr:{++session.CprPumps}", now);
        if (success) Ownership.ReportTriggered(key, now);
        Trace.Add(medic.ID, patient.ID, success ? "RCP: bomba eficaz" : "RCP: bomba sem efeito");
    }

    private void RefreshSlice(double now)
    {
        var budget = RefreshPerFrame;
        while (budget > 0 && refreshRequests.TryDequeue(out var id))
            if (Entity.FindEntityByID((ushort)id) is Character requested && Read(requested, now)) budget--;

        var characters = Character.CharacterList;
        for (var scanned = 0; budget > 0 && scanned < characters.Count; scanned++)
        {
            scanIndex = (scanIndex + 1) % characters.Count;
            var character = characters[scanIndex];
            if (board.TryGetValue(character.ID, out var entry) && now - entry.Snapshot.Time < RefreshIntervalSeconds) continue;
            if (Read(character, now)) budget--;
        }
    }

    private bool Read(Character character, double now)
    {
        if (!character.IsHuman || character.Removed) return false;
        var snapshot = PatientReader.Read(character, now);
        var assessment = Assessor.Assess(snapshot, ActiveCatalog.Conditions, lastArrestAt.TryGetValue(character.ID, out var arrest) ? arrest : null);
        // A última parada vista deixa a fibrilação logo depois dela com ameaça de pós-parada (03 §7).
        if (assessment.Findings.Any(f => f.ConditionId == Runtime.Profile?.ArrestConditionId)) lastArrestAt[character.ID] = now;
        board[character.ID] = (snapshot, assessment);
        return true;
    }

    private void CheckLiveness()
    {
        if (ModUnresponsive || Doses.ConsecutiveUncertainPatients(usesProfileHandler) < LivenessThreshold) return;
        ModUnresponsive = true;
        ActiveCatalog = ActiveCatalog.WithoutInterventions(i => i.UsesProfileHandler);
        Log.Warn("vivacidade", "NT sem resposta: 3 aplicações seguidas sem evidência; intervenções que dependem do handler do NT desativadas");
    }

    private static bool CanAct(int medicId) =>
        Entity.FindEntityByID((ushort)medicId) is Character { IsDead: false, IsUnconscious: false, IsIncapacitated: false } medic && medic.Stun <= 0;

    private static bool PatientGone(int patientId) =>
        Entity.FindEntityByID((ushort)patientId) is not Character { Removed: false, IsDead: false };

    private bool StillNeeded(AssignmentKey key) =>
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
