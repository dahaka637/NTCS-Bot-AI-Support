using System.Diagnostics;
using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Tentativa aplicada esperando evidência: a leitura de antes e o que a conferência precisa.</summary>
internal sealed record PendingEvidence(long AttemptId, AssignmentKey Key, Candidate Chosen, PatientSnapshot Before, double AppliedAt, float? ChargeBefore);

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

    /// <summary>Alta de ameaça que conta como piora do paciente (libera a reavaliação de quem não tinha o que fazer).</summary>
    private const float MaterialThreatRise = 0.05f;
    private const double RefreshIntervalSeconds = 0.5;

    /// <summary>Sem evidência depois de max(4 s, 2 ciclos do mod), a tentativa vira incerta.</summary>
    private const float MinExecutionBoundSeconds = 4;

    /// <summary>Incertezas seguidas em pacientes distintos que declaram o mod "sem resposta".</summary>
    private const int LivenessThreshold = 3;

    private readonly Dictionary<AssignmentKey, TreatmentSession> sessions = new();

    /// <summary>Paciente → última vez que um jogador o tinha selecionado.</summary>
    private readonly Dictionary<int, double> lastPlayerTouch = new();

    /// <summary>Jogador com o paciente há menos disto: intocável para os bots (desenho da cirurgia §7.3).</summary>
    private const double PlayerTouchSeconds = 10;

    /// <summary>Cirurgia de jogador (etapa aberta sem cirurgia nossa): intocável enquanto ele interagiu há menos disto.</summary>
    private const double PlayerSurgerySeconds = 60;
    private readonly Dictionary<int, double> spawnTimes = new();
    private readonly Dictionary<int, (PatientSnapshot Snapshot, Assessment Assessment)> board = new();
    private readonly Queue<int> refreshRequests = new();
    private readonly Dictionary<int, double> lastArrestAt = new();
    private readonly Func<int, bool> canAct = CanAct;
    private readonly Func<AssignmentKey, bool> stillNeeded;
    private readonly Func<string, bool> usesProfileHandler;
    private Dictionary<int, int> assignments = new();
    private readonly Dictionary<CharacterTeamType, int> actingMedics = new();
    private readonly Dictionary<int, double> lastIncapacitatedAt = new();
    private double nextExpire;
    private double nextDispatch;
    private bool switchedOff;
    private readonly List<PendingEvidence> pendingEvidence = [];
    private long tickTicks;
    private int tickCount;
    private double tickWindowStart;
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
        // Com os conteúdos (o tanque do Ambu): o item vazio pode ser preparado (03 §4).
        ItemIds = ActiveCatalog.Interventions.SelectMany(i => i.ItemIds.Concat(i.RequiredContent.Values.SelectMany(v => v))).ToHashSet();
        SurgeryItemIds = Runtime.Profile?.Surgery is { } surgery
            ? ActiveCatalog.Procedures.SelectMany(p => p.Steps).Where(s => s.Action == StepAction.Item).SelectMany(s => s.Tools)
                .Append(surgery.KitItemId).Append(surgery.AnestheticItemId).Append(surgery.AnalgesicItemId).ToHashSet()
            : [];
        foreach (var character in Character.CharacterList) OnCharacterCreated(character);
    }

    /// <summary>Tempo de jogo em segundos (pausa com o jogo).</summary>
    internal static double Now => Timing.TotalTime;

    internal Catalog ActiveCatalog { get; private set; }
    internal ValidationReport Report { get; }

    /// <summary>Itens que alguma intervenção ativa usa.</summary>
    internal IReadOnlySet<string> ItemIds { get; }

    /// <summary>Kit, anestésico, analgésico e consumíveis dos procedimentos ativos.</summary>
    internal IReadOnlySet<string> SurgeryItemIds { get; }

    /// <summary>O mod médico deixou de responder: as intervenções que dependem do handler dele saíram do catálogo ativo.</summary>
    internal bool ModUnresponsive { get; private set; }

    internal Ownership Ownership { get; } = new();
    internal Reservations Reservations { get; } = new();
    internal FailureMemory Failures { get; } = new();

    /// <summary>"Nada acionável" por paciente, para quem não sabe mais que quem olhou (02 §6.5).</summary>
    internal NothingActionableBoard Unactionable { get; } = new();
    internal DoseHistory Doses { get; } = new();
    internal Trace Trace { get; } = new();
    internal IReadOnlyDictionary<int, double> SpawnTimes => spawnTimes;
    internal IEnumerable<TreatmentSession> Sessions => sessions.Values;

    /// <summary>Última seleção feita para cada paciente, para o <c>ntcsbotai patient</c>.</summary>
    internal Dictionary<int, Selection> LastSelection { get; } = new();

    /// <summary>Última escolha de cirurgia por paciente, para o <c>ntcsbotai patient</c>.</summary>
    internal Dictionary<int, ProcedureSelection> LastProcedureSelection { get; } = new();

    /// <summary>Último aviso de escalonamento por paciente (cooldown de 120 s).</summary>
    internal Dictionary<int, double> LastEscalation { get; } = new();

    internal Assessment? AssessmentOf(int patientId) => board.TryGetValue(patientId, out var entry) ? entry.Assessment : null;

    internal PatientSnapshot? SnapshotOf(int patientId) => board.TryGetValue(patientId, out var entry) ? entry.Snapshot : null;

    /// <summary>Médico atribuído ao paciente pelo último despacho, ou <c>null</c>.</summary>
    internal int? AssignedMedic(int patientId) => assignments.TryGetValue(patientId, out var medic) ? medic : null;

    /// <summary>Médico substituto de cada equipe sem médico disponível (02 §6.5).</summary>
    internal IReadOnlyDictionary<CharacterTeamType, int> ActingMedics => actingMedics;

    internal bool IsActingMedic(int characterId) => actingMedics.ContainsValue(characterId);

    /// <summary>Tolerância do desmaio: sob o NT, quem está em parada "acorda" e "desmaia" a cada atualização do jogo.</summary>
    internal const double IncapacitatedGraceSeconds = 5;

    /// <summary>
    /// O atendimento vê o paciente a cada quadro: anota cada instante incapacitado (a leitura em fatias pegava só alguns).
    /// </summary>
    internal void NoteIncapacitated(Character character, double now)
    {
        if (character.IsIncapacitated) lastIncapacitatedAt[character.ID] = now;
    }

    /// <summary>Incapacitado agora ou há até <see cref="IncapacitatedGraceSeconds"/>, ou inconsciente pela fisiologia do mod.</summary>
    internal bool RecentlyIncapacitated(Character character, double now) =>
        character.IsIncapacitated || lastIncapacitatedAt.TryGetValue(character.ID, out var at) && now - at <= IncapacitatedGraceSeconds
        || board.TryGetValue(character.ID, out var entry) && Runtime.Profile?.Unconscious(entry.Snapshot) == true;

    internal IReadOnlyDictionary<int, int> Assignments => assignments;

    /// <summary>O médico tem um paciente aberto em cirurgia (prioridade 80, desenho da cirurgia §7.3).</summary>
    internal bool Operating(int medicId) => sessions.Values.Any(s => s.Outcome is null && s.Key.MedicId == medicId && s.Surgery is { WasOpen: true });

    /// <summary>Segundos desde que um jogador esteve com o paciente selecionado (tratando, olhando ou arrastando).</summary>
    internal double SincePlayerTouch(int patientId, double now) => lastPlayerTouch.TryGetValue(patientId, out var at) ? now - at : double.PositiveInfinity;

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

    /// <summary>Custo médio do <see cref="Tick"/> na última janela de 1 s, em milissegundos (meta: &lt; 0,3 ms com 16 bots).</summary>
    internal double AverageTickMs { get; private set; }

    /// <summary>Roda a cada quadro: lê pacientes em fatias; a cada 0,25 s expira mandatos, doses sem evidência e checa a vivacidade.</summary>
    internal void Tick()
    {
        var started = Stopwatch.GetTimestamp();
        TickCore();
        tickTicks += Stopwatch.GetTimestamp() - started;
        tickCount++;
        var real = Runtime.RealTime;
        if (real - tickWindowStart < 1) return;
        AverageTickMs = tickTicks * 1000.0 / Stopwatch.Frequency / tickCount;
        tickTicks = 0;
        tickCount = 0;
        tickWindowStart = real;
    }

    private void TickCore()
    {
        // Desligado nas configurações ou degradado: larga os atendimentos uma vez e para de ler e despachar até religar.
        if (!Runtime.Active)
        {
            if (!switchedOff) EndAll(Runtime.Degraded ? "degradado" : "NtcsBotAi desligado nas configurações");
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
        NotePlayerTouches(now);
        CheckEvidence(now);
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
        ChooseActingMedics();
        var patients = new List<PatientSlot>();
        foreach (var (id, entry) in board)
        {
            if (entry.Assessment.Category == TriageCategory.None || Entity.FindEntityByID((ushort)id) is not Character { IsDead: false, Removed: false } patient) continue;
            var owner = Ownership.OwnerOf(id);
            var session = owner is { } o && sessions.TryGetValue(new AssignmentKey(o, id), out var s) && s.Outcome is null ? s : null;
            var applying = session?.Step is SessionStep.Secure or SessionStep.Apply or SessionStep.Verify;
            var working = session is not null && session.Step != SessionStep.Approach;
            var prognosis = entry.Assessment.Prognosis ?? Prognosis.Stable;
            // Aberto pela sessão dona: não muda de mão. Intocável (desenho da cirurgia §7.3): ordem Aguardar; cirurgia de jogador que
            // ele mexeu há menos de 60 s; jogador com o paciente há pouco, para quem ainda não começou (só olhar a ficha não tira o
            // médico que já está trabalhando; o cirurgião bot pausa ao lado).
            var operating = session?.Surgery is { WasOpen: true };
            var touched = SincePlayerTouch(id, now);
            var playerSurgery = session?.Surgery is null && touched <= PlayerSurgerySeconds
                && entry.Snapshot.Readings.Any(r => r.Strength > 0 && ActiveCatalog.SurgicalStageIds.Contains(r.Id));
            // A ordem Aguardar cede na emergência que o bot não resolve sozinho (ADR-0020): desacordado, ameaça imediata, sem jogador.
            var waitHolds = DutyReader.HasWaitOrder(patient)
                && !WaitOrderPolicy.Yields(RecentlyIncapacitated(patient, now), entry.Assessment.MaxThreat, touched <= PlayerTouchSeconds);
            var handsOff = waitHolds || !operating && (playerSurgery || touched <= PlayerTouchSeconds && !working);
            patients.Add(new PatientSlot(id, entry.Assessment.MaxThreat, entry.Assessment.Category, patient.WorldPosition.X, patient.WorldPosition.Y,
                owner, applying, working, prognosis.Expectant, prognosis.SecondsToDeath, handsOff, operating, (int)patient.TeamID));
        }

        var helpers = new List<HelperSlot>();
        foreach (var character in Character.CharacterList)
        {
            if (character.IsDead || character.Removed || character.AIController is not HumanAIController ai || !RescueObjectives(ai).Any()) continue;
            var mandate = DutyReader.Mandate(character, ai.ObjectiveManager);
            // Fugindo ou em combate agora, o bot não vai atender ninguém (nem a si): outro fica com o paciente.
            var busy = ai.ObjectiveManager.CurrentObjective is AIObjectiveFindSafety or AIObjectiveCombat;
            if (mandate != Mandate.None)
                helpers.Add(new HelperSlot(character.ID, character.WorldPosition.X, character.WorldPosition.Y, DutyReader.MedicalSkillOf(character), mandate,
                    CanAct(character.ID) && !busy, (int)character.TeamID));
        }

        var skills = helpers.ToDictionary(h => h.MedicId, h => h.MedicalSkill);
        var next = Dispatcher.Assign(patients, helpers,
            (medic, patient) => Failures.Has(FailureMemory.Unreachable(medic, patient), now) || Failures.Has(FailureMemory.NothingActionable(medic, patient), now)
                || Unactionable.Excludes(patient, skills[medic], now, item => Carries(medic, item))
                || !Runtime.Options.SelfCare && medic == patient,
            (medic, patient) => Failures.Has(FailureMemory.Expired(medic, patient), now) ? Dispatcher.ExpiredPenaltyUnits : 0);

        foreach (var (patient, medic) in next)
        {
            if (assignments.TryGetValue(patient, out var previous) && previous == medic) continue;
            if (Ownership.OwnerOf(patient) is { } owner && owner != medic)
            {
                var old = new AssignmentKey(owner, patient);
                Ownership.Release(old);
                // A sessão antiga acaba aqui: o objetivo dela pode já ter saído do bot (veto), e as reservas dela prenderiam o
                // item (o único desfibrilador, por exemplo) por 60 s.
                if (sessions.TryGetValue(old, out var stale) && stale.Outcome is null) Close(stale, new SessionOutcome(OutcomeKind.Cancelled, "reatribuído"));
            }
            RefreshTargets(medic);
            if (assignments.TryGetValue(patient, out previous)) RefreshTargets(previous);
            Trace.Add(medic, patient, "atribuído pelo despacho");
        }
        assignments = new Dictionary<int, int>(next);
    }

    /// <summary>
    /// Sem médico bot disponível (vivo e consciente) na equipe, o bot com mais medicina age como médico; devolve o posto quando
    /// um médico volta. Faz parte da ajuda de não-médicos (<c>ntcsbotai.nonmedic</c>).
    /// </summary>
    private void ChooseActingMedics()
    {
        foreach (var team in new[] { CharacterTeamType.Team1, CharacterTeamType.Team2 })
        {
            var crew = Character.CharacterList
                .Where(c => c.TeamID == team && !c.Removed && c.AIController is HumanAIController ai && RescueObjectives(ai).Any())
                // Quem está em perigo imediato cuida de si: não assume como substituto.
                .Select(c => new CrewMember(c.ID, DutyReader.IsMedicByJob(c), !c.IsDead && !c.IsIncapacitated && AssessmentOf(c.ID)?.Category != TriageCategory.Immediate,
                    DutyReader.MedicalSkillOf(c)))
                .ToList();
            int? current = actingMedics.TryGetValue(team, out var id) ? id : null;
            var next = Runtime.Options.NonMedicLifeSaving ? ActingMedic.Choose(crew, current) : null;
            if (next == current) continue;
            if (next is { } chosen)
            {
                actingMedics[team] = chosen;
                if (Entity.FindEntityByID((ushort)chosen) is Character acting) Speech.ActingMedic(acting);
                RefreshTargets(chosen);
            }
            else actingMedics.Remove(team);
            if (current is { } previous) RefreshTargets(previous);
        }
    }

    private void NotePlayerTouches(double now)
    {
        foreach (var character in Character.CharacterList)
            if (character.IsPlayer && character.SelectedCharacter is { } selected) lastPlayerTouch[selected.ID] = now;
    }

    private static IEnumerable<MedicRescueAllObjective> RescueObjectives(HumanAIController ai) =>
        ai.ObjectiveManager.Objectives.Concat(ai.ObjectiveManager.CurrentOrders.Select(o => o.Objective)).OfType<MedicRescueAllObjective>();

    /// <summary>O socorrista leva o item consigo (inclusive em mochilas).</summary>
    private static bool Carries(int medicId, string itemId) =>
        Entity.FindEntityByID((ushort)medicId) is Character { Inventory: { } inventory } && inventory.FindItemByIdentifier(itemId.ToIdentifier(), recursive: true) is not null;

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

    /// <summary>Lê e avalia o paciente agora (ex.: imediatamente antes de aplicar), sem esperar a fatia de leitura.</summary>
    internal void RefreshNow(Character character) => Read(character, Now);

    private bool Read(Character character, double now)
    {
        if (!character.IsHuman || character.Removed) return false;
        var snapshot = PatientReader.Read(character, now);
        if (character.IsIncapacitated) lastIncapacitatedAt[character.ID] = now;
        var assessment = Assessor.Assess(snapshot, ActiveCatalog.Conditions, lastArrestAt.TryGetValue(character.ID, out var arrest) ? arrest : null,
            Runtime.Profile is { } profile ? profile.Prognose : null, Runtime.Profile is { } suspension ? suspension.Suspended : null);
        // A última parada vista deixa a fibrilação logo depois dela com ameaça de pós-parada (03 §7).
        if (assessment.Findings.Any(f => f.ConditionId == Runtime.Profile?.ArrestConditionId)) lastArrestAt[character.ID] = now;
        // O paciente piorou, desmaiou ou mudou de compartimento seguro/perigoso: quem não tinha o que fazer reavalia já.
        if (board.TryGetValue(character.ID, out var previous) && Changed(previous.Snapshot, previous.Assessment, snapshot, assessment))
        {
            Failures.ForgetPatient(FailureKind.NothingActionable, character.ID);
            Unactionable.Forget(character.ID);
        }
        board[character.ID] = (snapshot, assessment);
        return true;
    }

    private static bool Changed(PatientSnapshot before, Assessment was, PatientSnapshot after, Assessment now) =>
        now.Category > was.Category || now.MaxThreat > was.MaxThreat + MaterialThreatRise
        || after.Vitals.Conscious != before.Vitals.Conscious || after.Vitals.InUnsafeHull != before.Vitals.InUnsafeHull;

    /// <summary>Registra uma tentativa aplicada para a conferência central da evidência.</summary>
    internal void ExpectEvidence(PendingEvidence pending) => pendingEvidence.Add(pending);

    /// <summary>
    /// Confere a evidência de cada tentativa aplicada na leitura seguinte do quadro, com ou sem sessão (02 §6.3).
    /// Sem evidência até o prazo, sai da lista; o <see cref="DoseHistory.ExpireUnresolved"/> a marca incerta.
    /// </summary>
    private void CheckEvidence(double now)
    {
        for (var i = pendingEvidence.Count - 1; i >= 0; i--)
        {
            var pending = pendingEvidence[i];
            var signal = Runtime.DebugNtSilent || SnapshotOf(pending.Key.PatientId) is not { } after || after.Time <= pending.AppliedAt
                ? ExecutionSignal.None
                : pending.Chosen.Intervention.Evidence(EvidenceFor(pending, after));
            var id = pending.Chosen.Intervention.Id;
            switch (signal)
            {
                case ExecutionSignal.Triggered:
                    Doses.MarkTriggered(pending.AttemptId, now);
                    Ownership.ReportTriggered(pending.Key, now);
                    Trace.Add(pending.Key.MedicId, pending.Key.PatientId, $"efeito confirmado: {id}");
                    break;
                case ExecutionSignal.Failed:
                    Doses.MarkFailed(pending.AttemptId, now);
                    Trace.Add(pending.Key.MedicId, pending.Key.PatientId, $"falhou: {id}");
                    break;
                default:
                    if (now - pending.AppliedAt <= ExecutionBoundSeconds) continue;
                    Trace.Add(pending.Key.MedicId, pending.Key.PatientId, $"sem evidência: {id} (incerto)");
                    break;
            }
            pendingEvidence.RemoveAt(i);
        }
    }

    private static EvidenceInput EvidenceFor(PendingEvidence pending, PatientSnapshot after)
    {
        var item = pending.Chosen.Item?.ItemEntityId is { } itemId ? ItemFinder.Resolve(itemId) : null;
        var consumed = item is null || item.Removed || item.Condition <= 0;
        var batteryDrop = item is not null && pending.ChargeBefore is { } charge && Runtime.Inspector?.Charge(item) is { } current ? charge - current : 0;
        return new EvidenceInput(pending.Before, after, pending.Chosen.Site, consumed, batteryDrop);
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
