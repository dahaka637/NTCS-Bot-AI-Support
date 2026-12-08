namespace NtcsBotAi.Core;

/// <summary>
/// Um paciente que precisa de atendimento, como o despacho o vê. <c>OwnerApplying</c>: o dono está assegurando, aplicando ou
/// conferindo. <c>OwnerWorking</c>: o dono já passou da aproximação (busca o item, se posiciona, aplica). <c>Expectant</c> e
/// <c>SecondsToDeath</c> vêm do prognóstico (03 §2.6). <c>HandsOff</c>: intocável para os outros bots (ordem Aguardar,
/// cuidado de jogador). <c>OwnerOperating</c>: o dono está com o paciente aberto em cirurgia.
/// </summary>
public sealed record PatientSlot(int PatientId, float MaxThreat, TriageCategory Category, float X, float Y, int? Owner, bool OwnerApplying,
    bool OwnerWorking = false, bool Expectant = false, float SecondsToDeath = float.PositiveInfinity, bool HandsOff = false, bool OwnerOperating = false,
    int Team = 0);

/// <summary>Um bot que pode atender, como o despacho o vê.</summary>
public sealed record HelperSlot(int MedicId, float X, float Y, float MedicalSkill, Mandate Mandate, bool Available, int Team = 0);

/// <summary>
/// Despacho guloso (02 §6.5): pacientes por ameaça decrescente; cada um recebe o ajudante elegível de menor custo,
/// com permanência do dono atual e autocuidado como último recurso.
/// </summary>
public static class Dispatcher
{
    /// <summary>Distância vertical custa 3× (escadas).</summary>
    public const float VerticalPenalty = 3f;

    /// <summary>Outro ajudante só toma o paciente do dono se custar menos que esta fração do custo do dono.</summary>
    public const float StealFactor = 0.5f;

    /// <summary>Custo extra de o paciente tratar a si mesmo.</summary>
    public const float SelfPenaltyUnits = 1000f;

    /// <summary>Custo por ponto de skill médica abaixo de 50.</summary>
    public const float SkillPenaltyPerPoint = 20f;

    private const float SkillPenaltyThreshold = 50f;

    /// <summary>Custo extra de uma dupla cuja posse expirou há pouco (penalidade, não exclusão).</summary>
    public const float ExpiredPenaltyUnits = 5000f;


    /// <summary>Paciente → médico. <paramref name="penalty"/>(médico, paciente) soma custo (ex.: dupla expirada).</summary>
    public static IReadOnlyDictionary<int, int> Assign(IReadOnlyList<PatientSlot> patients, IReadOnlyList<HelperSlot> helpers,
        Func<int, int, bool> excluded, Func<int, int, float>? penalty = null)
    {
        var assignments = new Dictionary<int, int>();
        var busyWithOthers = new HashSet<int>();
        // Quem tem ameaça imediata à própria vida cuida de si antes de socorrer outro (e não conta como médico livre).
        var inOwnDanger = patients.Where(p => p.Category == TriageCategory.Immediate).Select(p => p.PatientId).ToHashSet();
        // Só a mesma equipe: o objetivo do bot só enumera os da equipe dele, e uma atribuição cruzada nunca vira atendimento.
        bool Usable(HelperSlot h, PatientSlot patient) => h.Available && h.Team == patient.Team && !excluded(h.MedicId, patient.PatientId)
            && (h.MedicId == patient.PatientId || !patient.HandsOff && !busyWithOthers.Contains(h.MedicId) && !inOwnDanger.Contains(h.MedicId));
        void Take(PatientSlot patient, int helperId)
        {
            assignments[patient.PatientId] = helperId;
            if (helperId != patient.PatientId) busyWithOthers.Add(helperId);
        }

        // Primeiro, o dono no meio da aplicação fica até conferir a evidência, mesmo que o mandato não cubra mais o paciente
        // (ex.: depois do torniquete o paciente cai para Minor) e mesmo que outro paciente seja mais grave: interromper um
        // curativo pela metade perderia o curativo e a evidência.
        // O dono operando também fica: o paciente aberto não muda de mão por distância ou mandato (desenho §7.3).
        foreach (var patient in patients.Where(p => p.OwnerApplying || p.OwnerOperating))
            if (helpers.FirstOrDefault(h => h.MedicId == patient.Owner) is { } applying && Usable(applying, patient))
                Take(patient, applying.MedicId);

        foreach (var patient in patients.Where(p => !assignments.ContainsKey(p.PatientId))
                     .OrderBy(TriageRank).ThenByDescending(p => p.MaxThreat).ThenBy(p => p.SecondsToDeath).ThenBy(p => p.PatientId))
        {
            var eligible = helpers
                .Where(h => Usable(h, patient))
                .Select(h => (Helper: h, Cost: Cost(h, patient, penalty)))
                .ToList();
            var medicFree = eligible.Any(e => e.Helper.Mandate == Mandate.Full);
            eligible = eligible.Where(e => Allowed(e.Helper, patient, medicFree)).OrderBy(e => e.Cost).ThenBy(e => e.Helper.MedicId).ToList();
            if (eligible.Count == 0) continue;

            var chosen = eligible[0];
            // O dono fica se já estiver trabalhando no paciente (buscar item, aplicar) ou se o outro não custar menos da metade:
            // trocar pela distância de quem saiu para buscar um item fazia o paciente passar de mão em mão. Médico dono nunca cede
            // para não-médico.
            if (patient.Owner is { } owner && eligible.FirstOrDefault(e => e.Helper.MedicId == owner) is { Helper: not null } current
                && (patient.OwnerWorking || chosen.Cost >= StealFactor * current.Cost
                    || current.Helper.Mandate == Mandate.Full && chosen.Helper.Mandate != Mandate.Full))
                chosen = current;

            Take(patient, chosen.Helper.MedicId);
        }
        return assignments;
    }

    /// <summary>
    /// Ordem de atendimento (02 §6.5): imediato recuperável, urgente, imediato expectante (morre antes de dar tempo de
    /// reverter), tardio, menor. O expectante não é abandonado: vem depois de quem tem mais chance com o atendimento agora.
    /// </summary>
    private static int TriageRank(PatientSlot p) => p.Category switch
    {
        TriageCategory.Immediate => p.Expectant ? 2 : 0,
        TriageCategory.Urgent => 1,
        TriageCategory.Delayed => 3,
        _ => 4,
    };

    private static float Cost(HelperSlot helper, PatientSlot patient, Func<int, int, float>? penalty) =>
        Math.Abs(helper.X - patient.X) + VerticalPenalty * Math.Abs(helper.Y - patient.Y)
        + SkillPenaltyPerPoint * Math.Max(0, SkillPenaltyThreshold - helper.MedicalSkill)
        + (helper.MedicId == patient.PatientId ? SelfPenaltyUnits : 0)
        + (penalty?.Invoke(helper.MedicId, patient.PatientId) ?? 0);

    /// <summary>Não-médico em outro paciente: só ameaça à vida, e só quando nenhum médico (ou substituto) está livre para ele.</summary>
    private static bool Allowed(HelperSlot helper, PatientSlot patient, bool medicFree) => helper.Mandate switch
    {
        Mandate.Full => true,
        Mandate.LifeSavingOnly => helper.MedicId == patient.PatientId || patient.Category == TriageCategory.Immediate && !medicFree,
        Mandate.SelfOnly => helper.MedicId == patient.PatientId,
        _ => false,
    };
}
