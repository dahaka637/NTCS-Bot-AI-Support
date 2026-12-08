using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class AssessorTests
{
    public static void ArterialCutOnArm_IsTierM_Immediate()
    {
        var a = Assessor.Assess(Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).At(), Fx.Nt.Conditions, null);
        Check.Equal(Tier.M, a.Findings[0].Tier);
        Check.Equal(BodySite.LeftArm, a.Findings[0].Site);
        Check.Equal(TriageCategory.Immediate, a.Category);
    }

    public static void ArterialCutUnderTourniquet_IsNotABleedFinding()
    {
        var a = Assessor.Assess(Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).With("tourniqueted", BodySite.LeftArm, 100).At(), Fx.Nt.Conditions, null);
        Check.False(a.Findings.Any(f => f.ConditionId == "arterial_bleed"));
    }

    public static void MinorBleeding_IsDelayed() =>
        Check.Equal(TriageCategory.Delayed, Assessor.Assess(Snap.Patient().With("bleeding", BodySite.LeftArm, 20).At(), Fx.Nt.Conditions, null).Category);

    public static void Healthy_IsNone() => Check.Equal(TriageCategory.None, Assessor.Assess(Snap.Patient().At(), Fx.Nt.Conditions, null).Category);

    public static void DeadPatient_HasNoFindings() =>
        Check.Equal(0, Assessor.Assess(Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).Dead().At(), Fx.Nt.Conditions, null).Findings.Count);

    // Incapacitated and drowning or out of air, with no other finding, enters dispatch.
    public static void UnconsciousInUnsafeHull_IsImmediate() =>
        Check.Equal(TriageCategory.Immediate, Assessor.Assess(Snap.Patient().Unconscious().UnsafeHull().At(), Fx.Nt.Conditions, null).Category);

    public static void UnconsciousInEmptySuit_IsImmediate() =>
        Check.Equal(TriageCategory.Immediate, Assessor.Assess(Snap.Patient().Unconscious().SuitWithoutAir().At(), Fx.Nt.Conditions, null).Category);

    // Conscious, they walk away: not a care case.
    public static void ConsciousInUnsafeHull_HasNoFinding() =>
        Check.Equal(TriageCategory.None, Assessor.Assess(Snap.Patient().UnsafeHull().At(), Fx.Nt.Conditions, null).Category);

    // In the stasis bag NT freezes the patient and forces arrest; treating would only waste medics and items.
    public static void Stasis_NoFindings() =>
        Check.Equal(TriageCategory.None, Assessor.Assess(Snap.Patient().WithBody("cardiacarrest", 100).WithBody("stasis", 3).Unconscious().At(), Fx.Nt.Conditions,
            null, suspended: Fx.Profile.Suspended).Category);
}
