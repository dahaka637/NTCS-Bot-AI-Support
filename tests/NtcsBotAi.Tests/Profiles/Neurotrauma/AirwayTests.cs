using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class AirwayTests
{
    public static void NeedleNeverWithoutPneumothoraxOrTamponade() =>
        Check.False(Sel(Snap.Patient().WithBody("hypoxemia", 50).At(), Fx.Medic(), Fx.InHand("needle")).Ranked.Any(c => c.Intervention.Id == "needle"));

    public static void NeedleAlwaysTargetsTorso() =>
        Check.Equal(BodySite.Torso, Sel(Snap.Patient().WithBody("pneumothorax", 40).At(), Fx.Medic(), Fx.InHand("needle")).Chosen!.Site);

    public static void NeedleLockedWhileNeedlecActive() =>
        Check.Null(Sel(Snap.Patient().WithBody("pneumothorax", 40).WithBody("needlec", 80).At(), Fx.Medic(), Fx.InHand("needle")).Chosen);

    public static void PneumothoraxOnTorsoLimb_IsStillFound() =>
        Check.Equal("needle", Sel(Snap.Patient().With("pneumothorax", BodySite.Torso, 40).At(), Fx.Medic(), Fx.InHand("needle")).Chosen!.Intervention.Id);

    public static void OverdoseArrest_ChoosesNaloxone_WhenSkillAllows() =>
        Check.Equal("naloxone", Sel(Snap.Patient().WithBody("respiratoryarrest", 100).WithBody("opiateoverdose", 70).Unconscious().At(), Fx.Medic(skill: 80), Fx.InHand("antinarc")).Chosen!.Intervention.Id);

    // By the XML formula, naloxone (req 39) almost never fails; what matters is not using it without an overdose.
    public static void NaloxoneBlocked_WithoutOverdose() =>
        Check.True(Sel(Snap.Patient().WithBody("respiratoryarrest", 100).WithBody("opiateoverdose", 10).Unconscious().At(), Fx.Medic(), Fx.InHand("antinarc")).Rejected.Any(x => x.Id == "naloxone"));

    public static void BvmRequiresTankInside() =>
        Check.False(Sel(Snap.Patient().WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(), Fx.InHand("bvm")).Ranked.Any(c => c.Intervention.Id.StartsWith("bvm")));

    public static void BvmWithOxygeniteTank_BeatsOxygenTank() =>
        Check.Equal("bvm_oxygenite", Sel(Snap.Patient().WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(),
            Fx.InHand("bvm", 100, ["oxygentank"]), Fx.InHand("bvm", 101, ["oxygenitetank"])).Chosen!.Intervention.Id);

    // NT puts the empty BVM in the medical cabinet: without loading a tank, the respiratory arrest went untreated and the medic stood idle.
    public static void EmptyBvm_LooseTank_ChosenWithPreparation()
    {
        var r = Sel(Snap.Patient().WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(), Fx.InWorld("bvm", 4, 300), Fx.InWorld("oxygentank", 6, 301));
        Check.Equal("bvm_oxygen", r.Chosen?.Intervention.Id);
        Check.Equal(301, r.Chosen?.Content?.ItemEntityId);
        Check.True(r.Chosen!.Item!.SecondsToHand > 6);
    }

    public static void EmptyBvm_NoTank_StillRejected() =>
        Check.Null(Sel(Snap.Patient().WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(), Fx.InHand("bvm")).Chosen);

    public static void LoadedBvm_BeatsEmptyOne() =>
        Check.Equal(101, Sel(Snap.Patient().WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(),
            Fx.InHand("bvm", 100), Fx.InWorld("bvm", 3, 101, ["oxygentank"]), Fx.InWorld("oxygentank", 3, 102)).Chosen?.Item?.ItemEntityId);
}
