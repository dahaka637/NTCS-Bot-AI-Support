using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class DispatcherTests
{
    private static PatientSlot P(int id, float threat, float x, int? owner = null, bool applying = false, TriageCategory c = TriageCategory.Immediate,
        bool working = false) =>
        new(id, threat, c, x, 0, owner, applying, working);

    private static HelperSlot H(int id, float x, Mandate m = Mandate.Full, float skill = 60) => new(id, x, 0, skill, m, true);

    /// <summary>Typical non-medic: only rescues life threats in others, low medical skill.</summary>
    private static HelperSlot N(int id, float x, float skill = 15) => new(id, x, 0, skill, Mandate.LifeSavingOnly, true);

    public static void AvailableMedic_PreferredOverDistantNonMedic()
    {
        // Patient alone, far from everyone: the medic goes, even if farther than a non-medic.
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
        // The owner left to fetch the item and ended up far away: stays the owner (without this the patient passed from hand to hand).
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
        // The medic also has an immediate threat: looks after themselves, and the non-medic (with a tourniquet) rescues the other.
        var a = Dispatcher.Assign([P(10, 0.95f, 0), P(5, 0.95f, 100)], [H(5, 100), N(1, 300)], (_, _) => false);
        Check.Equal(5, a[5]);
        Check.Equal(1, a[10]);
    }

    private static PatientSlot Dying(int id, float x) => P(id, 1.0f, x) with { Expectant = true, SecondsToDeath = 30 };

    public static void HandsOffPatient_OnlySelf()
    {
        // Patient with a Wait order or under player care: no other bot; they can treat themselves.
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
        // One medic and three wounded: the recoverable severe one comes before the one who dies before there is time to reverse it; the mild one last.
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
        // In the middle of a dressing on the delayed patient, an immediate one arrives: finishes the dressing before switching.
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
        Check.Equal(2, a[10]); // 100 + 20×30 = 700 versus 150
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
        Check.Equal(2, a[10]); // medic at 1200 ≤ 1500 covers: the non-medic is not used
    }

    public static void HelperTakesAtMostOneOtherPatient()
    {
        var a = Dispatcher.Assign([P(10, 0.9f, 0), P(11, 0.8f, 10)], [H(1, 0)], (_, _) => false);
        Check.Equal(1, a[10]);
        Check.False(a.ContainsKey(11));
    }

    public static void ApplyingOwner_KeepsPatient_WhenMandateNoLongerCovers()
    {
        // After the tourniquet the patient drops to Minor: the non-medic who is checking the evidence stays until the end.
        var a = Dispatcher.Assign([P(10, 0.01f, 0, owner: 1, applying: true, c: TriageCategory.Minor)], [H(1, 50, Mandate.LifeSavingOnly), H(10, 0, Mandate.LifeSavingOnly)], (_, _) => false);
        Check.Equal(1, a[10]);
    }

    public static void ApplyingOwner_Released_WhenExcludedOrUnavailable()
    {
        var p = P(10, 0.01f, 0, owner: 1, applying: true, c: TriageCategory.Minor);
        Check.Equal(10, Dispatcher.Assign([p], [H(1, 50, Mandate.LifeSavingOnly), H(10, 0, Mandate.LifeSavingOnly)], (m, _) => m == 1)[10]);
        Check.Equal(10, Dispatcher.Assign([p], [H(1, 50, Mandate.LifeSavingOnly) with { Available = false }, H(10, 0, Mandate.LifeSavingOnly)], (_, _) => false)[10]);
    }

    // The objective only enumerates its own team; dispatch must not trap the medic on a patient from another team.
    public static void NeverCrossesTeams()
    {
        var patients = new[] { P(1, 0.9f, 10) with { Team = 2 }, P(2, 0.6f, 500) with { Team = 1 } };
        var a = Dispatcher.Assign(patients, [H(100, 0) with { Team = 1 }], (_, _) => false);
        Check.False(a.ContainsKey(1));
        Check.Equal(100, a[2]);
    }

    // --- real players and optional care (ADR-0022) ---

    public static void Player_WinsOnlyAClinicalTie()
    {
        var bot = P(10, 0.5f, 0, c: TriageCategory.Urgent);
        var player = P(11, 0.5f, 0, c: TriageCategory.Urgent) with { IsPlayer = true };
        Check.Equal(1, Dispatcher.Assign([bot, player], [H(1, 0)], (_, _) => false)[11]);
        // A more urgent bot still comes first.
        var worse = P(12, 0.6f, 0, c: TriageCategory.Urgent);
        var a = Dispatcher.Assign([worse, player], [H(1, 0)], (_, _) => false);
        Check.True(a.ContainsKey(12) && !a.ContainsKey(11));
    }

    public static void OptionalOnly_LastAndOnlyByAMedic()
    {
        var real = P(10, 0.3f, 0, c: TriageCategory.Delayed);
        var optional = P(11, 0.3f, 0, c: TriageCategory.Minor) with { OptionalOnly = true };
        var one = Dispatcher.Assign([optional, real], [H(1, 0)], (_, _) => false);
        Check.True(one.ContainsKey(10) && !one.ContainsKey(11));
        var two = Dispatcher.Assign([optional, real], [H(1, 0), H(2, 0)], (_, _) => false);
        Check.True(two.ContainsKey(10) && two.ContainsKey(11));
        Check.False(Dispatcher.Assign([optional], [N(1, 0)], (_, _) => false).ContainsKey(11));
    }

    public static void OptionalOnly_NotWhileSomeoneWaitsForRealCare()
    {
        // The real patient is out of reach for the only medic: nobody gets optional care on that team.
        var real = P(10, 0.3f, 0, c: TriageCategory.Delayed);
        var optional = P(11, 0.3f, 0, c: TriageCategory.Minor) with { OptionalOnly = true };
        var unserved = new HashSet<int>();
        var a = Dispatcher.Assign([real, optional], [H(1, 0), H(2, 0)], (_, patient) => patient == 10, unservedTeams: unserved);
        Check.False(a.ContainsKey(11));
        Check.True(unserved.Contains(0));
    }
}
