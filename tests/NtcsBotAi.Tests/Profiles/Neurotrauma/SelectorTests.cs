using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class SelectorTests
{
    public static void ArterialBleed_ChoosesTourniquet_NotBandage()
    {
        var r = Sel(Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).With("bleeding", BodySite.LeftArm, 30).At(), Fx.Medic(),
            Fx.InHand("antibleeding1"), Fx.InWorld("tourniquet", 15));
        Check.Equal("tourniquet", r.Chosen!.Intervention.Id);
    }

    public static void LifeSavingOnly_DoesNotFallBackToMinorWork()
    {
        // Without a tourniquet: the medic does what they can (dislocation); the layperson rescuing another only handles what threatens life.
        var s = Snap.Patient().With("arterialcut", BodySite.LeftArm, 20).With("dislocation", BodySite.RightArm, 50).WithBody("analgesia", 10).At();
        Check.True(Sel(s, Fx.Medic(), Fx.InHand("wrench")).Chosen?.Intervention.Id.StartsWith("wrench") == true);
        Check.True(Sel(s, Fx.Medic(isMedic: false) with { LifeSavingOnly = true }, Fx.InHand("wrench")).Chosen is null);
        Check.Equal("tourniquet", Sel(s, Fx.Medic(isMedic: false) with { LifeSavingOnly = true }, Fx.InHand("wrench"), Fx.InHand("tourniquet", 101)).Chosen?.Intervention.Id);
    }

    public static void TreatedBleeding_OtherSiteGoesFirst()
    {
        // Effective dressing 1 s ago on the left leg: the right, still without a dressing, comes before a second dressing on the left.
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "bandage", BodySite.LeftLeg, 0, 2, 0).Id, 0);
        var s = Snap.Patient().With("bleeding", BodySite.LeftLeg, 60).With("bleeding", BodySite.RightLeg, 40).At(1);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(), [Fx.InHand("antibleeding2"), Fx.InHand("antibleeding1", 101)], h, 1, null, Fx.Nt);
        Check.Equal(BodySite.RightLeg, r.Chosen!.Site);
    }

    public static void WaitsForVentilation_InsteadOfFarTrip()
    {
        // Respiratory arrest, BVM in hand used 1 s ago (redose in 2 s): waiting is better than going to fetch blood far away.
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "bvm_oxygen", BodySite.Body, 0, 2, 0).Id, 0);
        var s = Snap.Patient().WithBody("respiratoryarrest", 100).WithBody("bloodloss", 60).Unconscious().At(1);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(),
            [Fx.InHand("bvm", 100, ["oxygentank"]), Fx.InWorld("antibloodloss2", 14, 201)], h, 1, null, Fx.Nt);
        Check.True(r.Chosen is null && r.Waiting);
    }

    public static void DoesNotWait_WhenOtherWorkIsAtHand()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "bvm_oxygen", BodySite.Body, 0, 2, 0).Id, 0);
        var s = Snap.Patient().WithBody("respiratoryarrest", 100).With("bleeding", BodySite.LeftArm, 60).Unconscious().At(1);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(),
            [Fx.InHand("bvm", 100, ["oxygentank"]), Fx.InHand("antibleeding1", 101)], h, 1, null, Fx.Nt);
        Check.Equal("bandage", r.Chosen?.Intervention.Id);
    }

    public static void WaitsForReusableToolCooldown()
    {
        // The NT BVM resets the condition for ~1 s after use: it is a short wait, not a reason to go to the cabinet.
        var s = Snap.Patient().WithBody("respiratoryarrest", 100).With("burn", BodySite.LeftArm, 20).Unconscious().At(1);
        var bvm = Fx.InHand("bvm", 100, ["oxygentank"]) with { Ready = false };
        var a = Assessor.Assess(s, Fx.Nt.Conditions, null);
        var r = TreatmentSelector.Select(a, Fx.Medic(), [bvm, Fx.InWorld("ointment", 14, 201)], new DoseHistory(), 1, null, Fx.Nt);
        Check.True(r.Chosen is null && r.Waiting);
        // Once the wait ceiling is passed, proceeds with what is available.
        Check.Equal("ointment", TreatmentSelector.Select(a, Fx.Medic(), [bvm, Fx.InWorld("ointment", 14, 201)], new DoseHistory(), 1, null, Fx.Nt, allowWait: false).Chosen?.Intervention.Id);
    }

    public static void DoesNotWait_ForShockDeviceWithoutBattery()
    {
        var s = Snap.Patient().WithBody("cardiacarrest", 100).With("burn", BodySite.LeftArm, 20).Unconscious().At(1);
        var aed = Fx.InHand("aed", 100, charges: 0) with { Ready = false };
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(simplePhysics: true), [aed, Fx.InWorld("ointment", 14, 201)], new DoseHistory(), 1, null, Fx.Nt);
        Check.False(r.Waiting);
    }

    public static void DoesNotWait_ForLongLockout()
    {
        // Adrenaline given 1 s ago (redose in 60 s): does not wait; proceeds with what is available.
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "adrenaline", BodySite.Body, 0, 2, 0).Id, 0);
        var s = Snap.Patient().WithBody("cardiacarrest", 100).Unconscious().At(1);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(), [Fx.InHand("adrenaline", 100), Fx.InWorld("aed", 14, 201, charges: 100)], h, 1, null, Fx.Nt);
        Check.False(r.Waiting);
        Check.True(r.Chosen is not null);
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
        var current = Pick(null, Fx.InWorld("antibleeding1", 3)).Chosen!;                                                                     // 0.45 / (1+3+2)
        Check.Equal("bandage", Pick(current, Fx.InWorld("antibleeding1", 3), Fx.InWorld("antibleeding2", 5, 201)).Chosen!.Intervention.Id); // 0.6/8 → 1.0× → keeps
        Check.Equal("plastiseal", Pick(current, Fx.InWorld("antibleeding1", 3), Fx.InHand("antibleeding2", 201)).Chosen!.Intervention.Id);  // 0.6/3 → 2.7× → switches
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

    private static Selection Fresh(PatientSnapshot s, Candidate current, params ItemOption[] items) =>
        TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(), items, new DoseHistory(), 0, current, Fx.Nt);

    // Another resolved the pneumothorax while this medic was arriving; the needle must not go in.
    public static void Needle_IndicationResolvedBeforeApply_NotViable()
    {
        var needle = Fx.InHand("needle");
        var chosen = Sel(Snap.Patient().WithBody("pneumothorax", 40).Unconscious().At(), Fx.Medic(), needle).Chosen!;
        Check.Equal("needle", chosen.Intervention.Id);
        Check.False(TreatmentSelector.StillViable(Fresh(Snap.Patient().Unconscious().At(), chosen, needle), chosen));
        Check.True(TreatmentSelector.StillViable(Fresh(Snap.Patient().WithBody("pneumothorax", 40).Unconscious().At(), chosen, needle), chosen));
    }

    // Fetching a cast from far away, the patient arrests; the reassessment switches to the reversal.
    public static void FetchingCast_NewArrest_Preempts()
    {
        var cast = Fx.InWorld("gypsum", 10);
        var leg = Snap.Patient().With("fracturedextremity", BodySite.LeftLeg, 50).With("bandaged", BodySite.LeftLeg, 50);
        var chosen = Sel(leg.At(), Fx.Medic(), cast).Chosen!;
        var fresh = Fresh(leg.WithBody("cardiacarrest", 100).Unconscious().At(), chosen, cast);
        Check.True(fresh.Chosen is { } other && !TreatmentSelector.SameChoice(other, chosen));
    }

    // The cover of an immediate threat only reorders among emergencies; it never puts it behind a cast.
    public static void RespiratoryArrest_JustVentilated_StillBeatsFracture()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "bvm_oxygen", BodySite.Body, 0, 2, 0).Id, 0);
        var s = Snap.Patient().WithBody("respiratoryarrest", 100).With("fracturedextremity", BodySite.LeftLeg, 50).With("bandaged", BodySite.LeftLeg, 50)
            .Unconscious().At(3);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(),
            [Fx.InHand("bvm", 100, ["oxygentank"]), Fx.InHand("gypsum", 101)], h, 3, null, Fx.Nt);
        Check.Equal("bvm_oxygen", r.Chosen?.Intervention.Id);
    }

    // At the time of applying, pending preparation (the BVM that lost its tank) does not count as ready.
    public static void StillViable_ForApply_RequiresNoPendingPreparation()
    {
        var arrest = Snap.Patient().WithBody("respiratoryarrest", 100).Unconscious().At();
        var chosen = Sel(arrest, Fx.Medic(), Fx.InHand("bvm", 100, ["oxygentank"])).Chosen!;
        var fresh = Fresh(arrest, chosen, Fx.InHand("bvm", 100), Fx.InWorld("oxygentank", 3, 301));
        Check.True(TreatmentSelector.StillViable(fresh, chosen));
        Check.False(TreatmentSelector.StillViable(fresh, chosen, readyToApply: true));
    }
}
