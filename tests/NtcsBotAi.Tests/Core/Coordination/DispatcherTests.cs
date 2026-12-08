using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class DispatcherTests
{
    private static PatientSlot P(int id, float threat, float x, int? owner = null, bool applying = false, TriageCategory c = TriageCategory.Immediate,
        bool working = false) =>
        new(id, threat, c, x, 0, owner, applying, working);

    private static HelperSlot H(int id, float x, Mandate m = Mandate.Full, float skill = 60) => new(id, x, 0, skill, m, true);

    /// <summary>Não-médico típico: só socorre ameaça à vida em outro, medicina baixa.</summary>
    private static HelperSlot N(int id, float x, float skill = 15) => new(id, x, 0, skill, Mandate.LifeSavingOnly, true);

    public static void AvailableMedic_PreferredOverDistantNonMedic()
    {
        // Paciente sozinho, longe de todos: o médico vai, mesmo mais longe que um não-médico.
        var a = Dispatcher.Assign([P(10, 0.95f, 0)], [N(1, 1600), H(2, 3000)], (_, _) => false);
        Check.Equal(2, a[10]);
    }

    public static void NonMedicAtHand_StillYieldsToFreeMedic()
    {
        var a = Dispatcher.Assign([P(10, 0.95f, 0)], [N(1, 300), H(2, 3000)], (_, _) => false);
        Check.Equal(2, a[10]);
    }

    public static void WorkingOwner_NotReplacedByCloserHelper()
    {
        // O dono saiu para buscar o item e ficou longe: continua dono (sem isto o paciente passava de mão em mão).
        var a = Dispatcher.Assign([P(10, 0.95f, 0, owner: 1, working: true)], [H(1, 2000), H(2, 10)], (_, _) => false);
        Check.Equal(1, a[10]);
    }

    public static void WorkingNonMedicOwner_HandsOverToFreeMedic()
    {
        var a = Dispatcher.Assign([P(10, 0.95f, 0, owner: 1, working: true)], [N(1, 100), H(2, 3000)], (_, _) => false);
        Check.Equal(2, a[10]);
    }

    public static void NonMedic_AnyDistance_WhenNoMedicAvailable()
    {
        var a = Dispatcher.Assign([P(10, 0.95f, 0)], [N(1, 2500), H(2, 100) with { Available = false }], (_, _) => false);
        Check.Equal(1, a[10]);
    }

    public static void MedicOwner_NotReplacedByNonMedicAtHand()
    {
        var a = Dispatcher.Assign([P(10, 0.95f, 0, owner: 2)], [N(1, 100), H(2, 3000)], (_, _) => false);
        Check.Equal(2, a[10]);
    }

    public static void DistantNonMedicOwner_ReplacedByAvailableMedic()
    {
        var a = Dispatcher.Assign([P(10, 0.95f, 0, owner: 1)], [N(1, 1600), H(2, 3000)], (_, _) => false);
        Check.Equal(2, a[10]);
    }

    public static void HelperWithOwnLifeThreat_TreatsSelfNotOthers()
    {
        // O médico também está com ameaça imediata: cuida de si, e o não-médico (com torniquete) socorre o outro.
        var a = Dispatcher.Assign([P(10, 0.95f, 0), P(5, 0.95f, 100)], [H(5, 100), N(1, 300)], (_, _) => false);
        Check.Equal(5, a[5]);
        Check.Equal(1, a[10]);
    }

    private static PatientSlot Dying(int id, float x) => P(id, 1.0f, x) with { Expectant = true, SecondsToDeath = 30 };

    public static void HandsOffPatient_OnlySelf()
    {
        // Paciente com ordem Aguardar ou sob cuidado de jogador: nenhum outro bot; ele mesmo pode se tratar.
        var handsOff = P(10, 0.95f, 0) with { HandsOff = true };
        Check.False(Dispatcher.Assign([handsOff], [H(1, 10)], (_, _) => false).ContainsKey(10));
        Check.Equal(10, Dispatcher.Assign([handsOff], [H(1, 10), H(10, 0)], (_, _) => false)[10]);
    }

    public static void OperatingOwner_KeptEvenIfMuchFarther() =>
        Check.Equal(1, Dispatcher.Assign([P(10, 0.5f, 0, owner: 1) with { OwnerOperating = true }], [H(1, 3000), H(2, 10)], (_, _) => false)[10]);

    public static void OperatingOwner_ReleasedWhenUnavailable() =>
        Check.Equal(2, Dispatcher.Assign([P(10, 0.5f, 0, owner: 1) with { OwnerOperating = true }], [H(1, 3000) with { Available = false }, H(2, 10)], (_, _) => false)[10]);

    public static void SalvageableBeforeExpectant()
    {
        // Um médico e três feridos: o grave recuperável vem antes do que morre antes de dar tempo de reverter; o leve por último.
        var a = Dispatcher.Assign([Dying(10, 0), P(11, 0.95f, 50), P(12, 0.3f, 20, c: TriageCategory.Delayed)], [H(1, 500)], (_, _) => false);
        Check.Equal(1, a[11]);
        Check.False(a.ContainsKey(10));
    }

    public static void ExpectantStillTreated_WhenNoSalvageableCompetes() =>
        Check.Equal(1, Dispatcher.Assign([Dying(10, 0), P(12, 0.3f, 20, c: TriageCategory.Delayed)], [H(1, 500)], (_, _) => false)[10]);

    public static void ExpectantGetsNonMedic_WhileMedicSavesSalvageable()
    {
        var a = Dispatcher.Assign([Dying(10, 0), P(11, 0.95f, 50)], [H(1, 500), N(2, 100)], (_, _) => false);
        Check.Equal(1, a[11]);
        Check.Equal(2, a[10]);
    }

    public static void ApplyingElsewhere_FinishesBeforeMovingToWorse()
    {
        // No meio de um curativo no paciente tardio, chega um imediato: termina o curativo antes de trocar.
        var a = Dispatcher.Assign([P(12, 0.3f, 0, owner: 1, applying: true, c: TriageCategory.Delayed), P(11, 0.95f, 50)], [H(1, 10)], (_, _) => false);
        Check.Equal(1, a[12]);
        Check.False(a.ContainsKey(11));
    }

    public static void NonMedic_TakesSecondPatient_WhenMedicBusyWithWorse()
    {
        var a = Dispatcher.Assign([P(10, 0.99f, 0), P(11, 0.9f, 5000)], [H(2, 100), N(1, 2500)], (_, _) => false);
        Check.Equal(2, a[10]);
        Check.Equal(1, a[11]);
    }

    public static void HigherSkillPreferred_WhenDistanceSimilar()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0)], [H(1, 100, skill: 20), H(2, 150, skill: 70)], (_, _) => false);
        Check.Equal(2, a[10]); // 100 + 20×30 = 700 contra 150
    }

    public static void MostThreatenedPatientGetsNearestEligibleHelper()
    {
        var a = Dispatcher.Assign([P(10, 0.5f, 0), P(11, 0.95f, 1000)], [H(1, 900), H(2, 0)], (_, _) => false);
        Check.Equal(1, a[11]);
        Check.Equal(2, a[10]);
    }

    public static void OwnerIsKept_WhenApplying_EvenIfCloserHelperAppears()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0, owner: 1, applying: true)], [H(1, 2000), H(2, 10)], (_, _) => false);
        Check.Equal(1, a[10]);
    }

    public static void OwnerReplaced_WhenMuchCloser_AndNotApplying()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0, owner: 1)], [H(1, 2000), H(2, 10)], (_, _) => false);
        Check.Equal(2, a[10]);
    }

    public static void LifeSavingOnlyHelper_NotAssignedToDelayedPatient()
    {
        var a = Dispatcher.Assign([P(10, 0.3f, 0, c: TriageCategory.Delayed)], [H(1, 0, Mandate.LifeSavingOnly)], (_, _) => false);
        Check.False(a.ContainsKey(10));
    }

    public static void NearbyMedicBeatsSelfCare()
    {
        var a = Dispatcher.Assign([P(5, 0.9f, 0)], [H(5, 0), H(1, 300)], (_, _) => false);
        Check.Equal(1, a[5]);
    }

    public static void SelfCare_WhenNobodyElse() => Check.Equal(5, Dispatcher.Assign([P(5, 0.9f, 0)], [H(5, 0)], (_, _) => false)[5]);

    public static void ExcludedPairs_AreSkipped()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0)], [H(1, 0), H(2, 500)], (m, p) => m == 1);
        Check.Equal(2, a[10]);
    }

    public static void ExpiredPair_IsPenalized_NotExcluded()
    {
        Func<int, int, float> pen = (m, p) => m == 1 ? Dispatcher.ExpiredPenaltyUnits : 0;
        Check.Equal(2, Dispatcher.Assign([P(10, 0.9f, 0)], [H(1, 0), H(2, 500)], (_, _) => false, pen)[10]);
        Check.Equal(1, Dispatcher.Assign([P(10, 0.9f, 0)], [H(1, 0)], (_, _) => false, pen)[10]);
    }

    public static void LifeSavingOnly_NotUsed_WhenFullHelperCovers()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0)], [H(1, 100, Mandate.LifeSavingOnly), H(2, 1200)], (_, _) => false);
        Check.Equal(2, a[10]); // médico a 1200 ≤ 1500 cobre: o não-médico não é usado
    }

    public static void HelperTakesAtMostOneOtherPatient()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0), P(11, 0.8f, 10)], [H(1, 0)], (_, _) => false);
        Check.Equal(1, a[10]);
        Check.False(a.ContainsKey(11));
    }

    public static void ApplyingOwner_KeepsPatient_WhenMandateNoLongerCovers()
    {
        // Depois do torniquete o paciente cai para Minor: o não-médico que está conferindo a evidência fica até o fim.
        var a = Dispatcher.Assign([P(10, 0.01f, 0, owner: 1, applying: true, c: TriageCategory.Minor)], [H(1, 50, Mandate.LifeSavingOnly), H(10, 0, Mandate.LifeSavingOnly)], (_, _) => false);
        Check.Equal(1, a[10]);
    }

    public static void ApplyingOwner_Released_WhenExcludedOrUnavailable()
    {
        var p = P(10, 0.01f, 0, owner: 1, applying: true, c: TriageCategory.Minor);
        Check.Equal(10, Dispatcher.Assign([p], [H(1, 50, Mandate.LifeSavingOnly), H(10, 0, Mandate.LifeSavingOnly)], (m, _) => m == 1)[10]);
        Check.Equal(10, Dispatcher.Assign([p], [H(1, 50, Mandate.LifeSavingOnly) with { Available = false }, H(10, 0, Mandate.LifeSavingOnly)], (_, _) => false)[10]);
    }

    // o objetivo só enumera a própria equipe; o despacho não pode prender o médico num paciente de outra.
    public static void NeverCrossesTeams()
    {
        var patients = new[] { P(1, 0.9f, 10) with { Team = 2 }, P(2, 0.6f, 500) with { Team = 1 } };
        var a = Dispatcher.Assign(patients, [H(100, 0) with { Team = 1 }], (_, _) => false);
        Check.False(a.ContainsKey(1));
        Check.Equal(100, a[2]);
    }
}
