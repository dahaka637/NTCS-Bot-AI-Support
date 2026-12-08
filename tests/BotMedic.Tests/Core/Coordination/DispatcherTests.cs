using BotMedic.Core;

namespace BotMedic.Tests;

public static class DispatcherTests
{
    private static PatientSlot P(int id, float threat, float x, int? owner = null, bool applying = false, TriageCategory c = TriageCategory.Immediate) =>
        new(id, threat, c, x, 0, owner, applying);

    private static HelperSlot H(int id, float x, Mandate m = Mandate.Full, float skill = 60) => new(id, x, 0, skill, m, true);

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
}
