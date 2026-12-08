using BotMedic.Core;
using static BotMedic.Tests.Fx;

namespace BotMedic.Tests;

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

    // ETR do AED a 15 s ≈ 30,9 s contra RCP ≈ 125 s (skill 60): o socorrista sozinho vai buscar o AED.
    public static void ReachableAed_BeatsIndefiniteCpr() =>
        Check.Equal("aed", Sel(Arrest(), Fx.Medic(), Fx.InWorld("aed", 15)).Chosen!.Intervention.Id);

    // skill 60 → P = 0,3. Sem a regra de carga, o AED venceria (ETR 15,9 s contra 20,2 s); com 1 choque, 1 − 0,7¹ = 0,3 < 0,5 → adrenalina.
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
}
