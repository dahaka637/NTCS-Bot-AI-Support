using BotMedic.Core;
using static BotMedic.Tests.Fx;

namespace BotMedic.Tests;

public static class SelectorTests
{
    public static void ArterialBleed_ChoosesTourniquet_NotBandage()
    {
        var r = Sel(Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).With("bleeding", BodySite.LeftArm, 30).At(), Fx.Medic(),
            Fx.InHand("antibleeding1"), Fx.InWorld("tourniquet", 15));
        Check.Equal("tourniquet", r.Chosen!.Intervention.Id);
    }

    public static void NeverTourniquetOnHeadOrTorso()
    {
        var r = Sel(Snap.Patient().With("arterialcut", BodySite.Head, 20).At(), Fx.Medic(), Fx.InHand("tourniquet"));
        Check.False(r.Ranked.Any(c => c.Intervention.Id == "tourniquet"));
    }

    public static void PrefersItemInHand_WhenScoresClose()
    {
        var r = Sel(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(), Fx.Medic(), Fx.InHand("antibleeding1"), Fx.InWorld("antibleeding2", 25));
        Check.Equal("bandage", r.Chosen!.Intervention.Id);
    }

    public static void RiskGate_BlocksGlueForLowSkill()
    {
        var r = Sel(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(), Fx.Medic(skill: 0), Fx.InHand("antibleeding3"));
        Check.True(r.Rejected.Any(x => x.Id == "antibiotic_glue"));
    }

    public static void LockedOutIntervention_IsRejectedWithReason()
    {
        var h = new DoseHistory();
        var t = h.Record(1, 1, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.MarkTriggered(t.Id, 0);
        var s = Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(1);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(), [Fx.InHand("antibleeding1")], h, 1, null, Fx.Nt);
        Check.True(r.Rejected.Any(x => x.Id == "bandage"));
    }

    public static void CurrentCandidate_IsKept_UnlessBeatenBySwitchMargin()
    {
        var a = Assessor.Assess(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(), Fx.Nt.Conditions, null);
        Selection Pick(Candidate? cur, params ItemOption[] it) => TreatmentSelector.Select(a, Fx.Medic(), it, new DoseHistory(), 1, cur, Fx.Nt);
        var current = Pick(null, Fx.InWorld("antibleeding1", 3)).Chosen!;                                                                     // 0,45 / (1+3+2)
        Check.Equal("bandage", Pick(current, Fx.InWorld("antibleeding1", 3), Fx.InWorld("antibleeding2", 5, 201)).Chosen!.Intervention.Id); // 0,6/8 → 1,0× → mantém
        Check.Equal("plastiseal", Pick(current, Fx.InWorld("antibleeding1", 3), Fx.InHand("antibleeding2", 201)).Chosen!.Intervention.Id);  // 0,6/3 → 2,7× → troca
    }

    public static void HigherBandFinding_PreemptsCurrentWithoutMargin()
    {
        var bleeding = Assessor.Assess(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(), Fx.Nt.Conditions, null);
        var current = TreatmentSelector.Select(bleeding, Fx.Medic(), [Fx.InHand("antibleeding1")], new DoseHistory(), 0, null, Fx.Nt).Chosen!;
        var arterial = Assessor.Assess(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).With("arterialcut", BodySite.RightLeg, 20).At(), Fx.Nt.Conditions, null);
        var r = TreatmentSelector.Select(arterial, Fx.Medic(), [Fx.InHand("antibleeding1"), Fx.InWorld("tourniquet", 60)], new DoseHistory(), 1, current, Fx.Nt);
        Check.Equal("tourniquet", r.Chosen!.Intervention.Id);
    }

    public static void ContaminatedItem_LosesTieToClean()
    {
        var r = Sel(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(), Fx.Medic(),
            Fx.InHand("antibleeding1", 100, ["sepsis"]), Fx.InHand("antibleeding1", 101));
        Check.Equal(101, r.Chosen!.Item!.ItemEntityId);
    }

    public static void MissingItem_IsRejected() =>
        Check.True(Sel(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At(), Fx.Medic()).Rejected.Any(x => x.Id == "bandage"));

    public static void DeadPatient_YieldsNothing() =>
        Check.Null(Sel(Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).Dead().At(), Fx.Medic(), Fx.InHand("tourniquet")).Chosen);
}
