using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class ResuscitationTests
{
    private static PatientSnapshot Arrest() => Snap.Patient().WithBody("cardiacarrest", 100).Unconscious().At();

    public static void AedInHand_BeatsFetchingAdrenaline() =>
        Check.Equal("aed", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed"), Fx.InWorld("adrenaline", 20)).Chosen!.Intervention.Id);

    public static void AdrenalineAndAedInHand_ChoosesAdrenalineFirst() =>
        Check.Equal("adrenaline", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed"), Fx.InHand("adrenaline")).Chosen!.Intervention.Id);

    public static void AfterAdrenaline_FibrillationKeepsPostArrestThreat()
    {
        var a = Assessor.Assess(Snap.Patient().WithBody("fibrillation", 20).At(30), Fx.Nt.Conditions, lastArrestAt: 0);
        Check.True(a.Findings.First(f => f.ConditionId == "fibrillation").Threat >= 0.9f);
    }

    public static void CprBlocked_InSimplePhysics() =>
        Check.False(Sel(Arrest(), Fx.Medic(simplePhysics: true)).Ranked.Any(c => c.Intervention.Id == "cpr"));

    public static void CprChosen_WhenNothingElseAvailable() => Check.Equal("cpr", Sel(Arrest(), Fx.Medic()).Chosen!.Intervention.Id);

    // AED ETR at 15 s ≈ 30.9 s versus CPR ≈ 125 s (skill 60): the lone rescuer goes to fetch the AED.
    public static void ReachableAed_BeatsIndefiniteCpr() =>
        Check.Equal("aed", Sel(Arrest(), Fx.Medic(), Fx.InWorld("aed", 15)).Chosen!.Intervention.Id);

    // skill 60 → P = 0.3. Without the charge rule, the AED would win (ETR 15.9 s versus 20.2 s); with 1 shock, 1 − 0.7¹ = 0.3 < 0.5 → adrenaline.
    public static void AedWithOneChargeLeft_PrefersAdrenalinePath() =>
        Check.Equal("adrenaline", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 1), Fx.InWorld("adrenaline", 15)).Chosen!.Intervention.Id);

    public static void AedWithoutCharge_IsNeverChosen() =>
        Check.False(Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0)).Ranked.Any(c => c.Intervention.Id == "aed"));

    public static void TourniquetInHand_PreemptsArrest_ButNotWhenFarAway()
    {
        var s = Snap.Patient().WithBody("cardiacarrest", 100).With("arterialcut", BodySite.LeftLeg, 30).Unconscious().At();
        Check.Equal("tourniquet", Sel(s, Fx.Medic(), Fx.InHand("tourniquet"), Fx.InHand("aed")).Chosen!.Intervention.Id);
        Check.Equal("aed", Sel(s, Fx.Medic(), Fx.InWorld("tourniquet", 20), Fx.InHand("aed")).Chosen!.Intervention.Id);
    }

    // Player report: CPR switching on and off and a medic standing idle beside the patient. In arrest, NT removes consciousness within seconds: the base game's "conscious"
    // in that interval must not remove CPR from the candidates.
    public static void Cpr_ArrestWhileStillConscious_IsChosen() =>
        Check.Equal("cpr", Sel(Snap.Patient().WithBody("cardiacarrest", 100).At(), Fx.Medic()).Chosen?.Intervention.Id);

    public static void Cpr_FibrillationJustWokeUp_KeepsCpr() =>
        Check.True(Sel(Snap.Patient().WithBody("fibrillation", 20).RecentlyIncapacitated().At(), Fx.Medic()).Ranked.Any(c => c.Intervention.Id == "cpr"));

    public static void Cpr_FibrillationAwake_Blocked() =>
        Check.False(Sel(Snap.Patient().WithBody("fibrillation", 20).At(), Fx.Medic()).Ranked.Any(c => c.Intervention.Id == "cpr"));

    // The AED charge rule only applies with an adrenaline that can be used now.
    public static void LowChargeAed_AdrenalineStillActing_KeepsAed() =>
        Check.Equal("aed", Sel(Snap.Patient().WithBody("cardiacarrest", 100).WithBody("afadrenaline", 40).Unconscious().At(), Fx.Medic(),
            Fx.InHand("aed", charges: 1), Fx.InHand("adrenaline", 101)).Chosen?.Intervention.Id);

    public static void LowChargeAed_AdrenalineLockedOut_KeepsAed()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "adrenaline", BodySite.Body, 0, 2, 0).Id, 0);
        var s = Snap.Patient().WithBody("cardiacarrest", 100).Unconscious().At(10);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(), [Fx.InHand("aed", charges: 1), Fx.InHand("adrenaline", 101)],
            h, 10, null, Fx.Nt);
        Check.Equal("aed", r.Chosen?.Intervention.Id);
    }

    // Focus on arrest: without circulation, ventilating, transfusing and bandaging a small cut change nothing; CPR continues.
    public static void Arrest_CprBeatsBvmTransfusionAndMinorBleeding()
    {
        var s = Snap.Patient().WithBody("cardiacarrest", 100).WithBody("respiratoryarrest", 100).WithBody("bloodloss", 60)
            .With("bleeding", BodySite.LeftArm, 20).Unconscious().At();
        Check.Equal("cpr", Sel(s, Fx.Medic(), Fx.InHand("bvm", 100, ["oxygentank"]), Fx.InHand("antibloodloss2", 101), Fx.InHand("antibleeding1", 102))
            .Chosen?.Intervention.Id);
    }

    // AED refilling: compressions continue until it is ready.
    public static void CoolingAed_KeepsCpr() =>
        Check.Equal("cpr", Sel(Arrest(), Fx.Medic(), new ItemOption("aed", ItemSource.InHand, 0, 100, Ready: false, Charges: 3)).Chosen?.Intervention.Id);

    // Post-arrest fibrillation with respiratory arrest: after one ventilation, the shock comes before the next.
    public static void PostArrestFibrillation_AfterBvm_AedNext()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "bvm_oxygen", BodySite.Body, 0, 2, 8).Id, 8);
        var s = Snap.Patient().WithBody("fibrillation", 20).WithBody("respiratoryarrest", 100).Unconscious().At(11);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, lastArrestAt: 5), Fx.Medic(),
            [Fx.InHand("aed"), Fx.InHand("bvm", 101, ["oxygentank"])], h, 11, null, Fx.Nt);
        Check.Equal("aed", r.Chosen?.Intervention.Id);
    }

    // Without arrest, fibrillation is not the focus: ventilation keeps competing.
    public static void Fibrillation_NoArrest_BvmStillCompetes() =>
        Check.Equal("bvm_oxygen", Sel(Snap.Patient().WithBody("fibrillation", 30).WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(),
            Fx.InHand("bvm", 100, ["oxygentank"])).Chosen?.Intervention.Id);

    // Player request: an AED or defibrillator with a spent battery gets a fresh battery from the submarine before the shock.
    public static void DepletedAedBattery_SwappedWithLooseBattery()
    {
        var r = Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), Fx.InWorld("batterycell", 5, 301));
        Check.Equal("aed", r.Chosen?.Intervention.Id);
        Check.Equal(301, r.Chosen?.Content?.ItemEntityId);
        Check.Null(r.Chosen?.Item?.Charges);
    }

    public static void DepletedAedBattery_FulguriumAccepted() =>
        Check.Equal("fulguriumbatterycell", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), Fx.InWorld("fulguriumbatterycell", 5, 301))
            .Chosen?.Content?.ItemId);

    public static void DepletedAedBattery_NoSpare_NotChosen() =>
        Check.False(Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0)).Ranked.Any(c => c.Intervention.Id == "aed"));

    public static void DepletedDefibrillator_GetsBattery() =>
        Check.Equal(301, Sel(Snap.Patient().WithBody("fibrillation", 30).Unconscious().At(), Fx.Medic(skill: 90),
            Fx.InHand("defibrillator", charges: 0), Fx.InWorld("batterycell", 4, 301)).Ranked.FirstOrDefault(c => c.Intervention.Id == "defibrillator")?.Content?.ItemEntityId);

    // A drained battery (the AED's own, in the inventory) is not a refill; a good one from the cabinet is.
    public static void Refill_IgnoresSpentContent()
    {
        var spent = new ItemOption("batterycell", ItemSource.Inventory, 1, 300, Ready: false, Charges: 0);
        Check.Equal(301, Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), spent, Fx.InWorld("batterycell", 6, 301, charges: 5)).Chosen?.Content?.ItemEntityId);
    }

    // The new battery's charge passes to the prepared AED; with only one shock and adrenaline at hand, adrenaline comes first.
    public static void WeakSpareBattery_KeepsAdrenalinePreference() =>
        Check.Equal("adrenaline", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), Fx.InWorld("batterycell", 6, 301, charges: 1), Fx.InHand("adrenaline", 102))
            .Chosen?.Intervention.Id);
}
