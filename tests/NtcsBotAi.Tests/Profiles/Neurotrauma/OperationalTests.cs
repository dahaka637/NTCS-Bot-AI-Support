using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class OperationalTests
{
    public static void Gypsum_RequiresCleanBandageFirst()
    {
        var s = Snap.Patient().With("fracturedextremity", BodySite.LeftLeg, 60).At();
        Check.Equal("fracture_bandage", Sel(s, Fx.Medic(), Fx.InHand("gypsum"), Fx.InHand("antibleeding1")).Chosen!.Intervention.Id);
        var s2 = Snap.Patient().With("fracturedextremity", BodySite.LeftLeg, 60).With("bandaged", BodySite.LeftLeg, 40).At();
        Check.Equal("gypsum", Sel(s2, Fx.Medic(), Fx.InHand("gypsum")).Chosen!.Intervention.Id);
    }

    public static void Dislocation_WithoutAnalgesia_GivesMorphineFirst()
    {
        // Without the skill for cold reduction: the analgesic comes first and unlocks the wrench (in game, dislocations stayed forever).
        var cold = Snap.Patient().With("dislocation", BodySite.RightArm, 50).At();
        Check.Equal("morphine", Sel(cold, Fx.Medic(skill: 45), Fx.InHand("wrench"), Fx.InHand("antidama1", 101)).Chosen?.Intervention.Id);
        var warm = Snap.Patient().With("dislocation", BodySite.RightArm, 50).WithBody("analgesia", 10).At();
        Check.Equal("wrench_analgesic", Sel(warm, Fx.Medic(skill: 45), Fx.InHand("wrench"), Fx.InHand("antidama1", 101)).Chosen?.Intervention.Id);
    }

    public static void Wrench_UsesLowRequirement_OnlyWithAnalgesia()
    {
        var cold = Snap.Patient().With("dislocation", BodySite.RightArm, 50).At();
        Check.True(Sel(cold, Fx.Medic(skill: 40), Fx.InHand("wrench")).Rejected.Any(x => x.Id == "wrench_cold"));
        var warm = Snap.Patient().With("dislocation", BodySite.RightArm, 50).WithBody("analgesia", 10).At();
        Check.Equal("wrench_analgesic", Sel(warm, Fx.Medic(skill: 40), Fx.InHand("wrench")).Chosen!.Intervention.Id);
    }

    public static void OperationalNeverBeforeLifeThreat()
    {
        var s = Snap.Patient().With("fracturedextremity", BodySite.LeftLeg, 60).With("arterialcut", BodySite.LeftArm, 30).At();
        Check.Equal("tourniquet", Sel(s, Fx.Medic(), Fx.InHand("gypsum"), Fx.InHand("antibleeding1"), Fx.InHand("tourniquet")).Chosen!.Intervention.Id);
    }

    public static void Opioid_LockedOut_WhenOverdoseRising() =>
        Check.True(Sel(Snap.Patient().WithBody("severepain", 5).WithBody("opiateoverdose", 25).At(), Fx.Medic(), Fx.InHand("antidama1")).Rejected.Any(x => x.Id == "morphine"));

    public static void NeckFracture_BandagesHead() =>
        Check.Equal(BodySite.Head, Sel(Snap.Patient().With("fracturedneck", BodySite.Head, 100).At(), Fx.Medic(), Fx.InHand("antibleeding1")).Chosen!.Site);

    public static void Tweezers_OnlyWhenStable()
    {
        // Urgent patient (bleeding 40 with no bandage available): no option in the high band, and the tweezers are rejected by the category
        var s = Snap.Patient().With("foreignbody", BodySite.LeftArm, 20).With("gunshotwound", BodySite.LeftArm, 10).With("bleeding", BodySite.RightLeg, 40).At();
        var r = Sel(s, Fx.Medic(), Fx.InHand("tweezers"));
        Check.True(r.Rejected.Any(x => x.Id == "tweezers"));
        Check.Null(r.Chosen);
    }

    public static void Burn_ChoosesOintment() =>
        Check.Equal("ointment", Sel(Snap.Patient().With("burn", BodySite.RightArm, 20).At(), Fx.Medic(), Fx.InHand("ointment")).Chosen!.Intervention.Id);

    // Each extraction adds 5 shock; above 30 respiratory arrest follows. With shock ≥ 20, the tweezers wait.
    public static void Tweezers_Shock20Blocked()
    {
        var wound = Snap.Patient().With("foreignbody", BodySite.LeftArm, 20).With("gunshotwound", BodySite.LeftArm, 10);
        Check.Equal("tweezers", Sel(wound.At(), Fx.Medic(), Fx.InHand("tweezers")).Chosen?.Intervention.Id);
        Check.False(Sel(wound.WithBody("traumaticshock", 22).At(), Fx.Medic(), Fx.InHand("tweezers")).Ranked.Any(c => c.Intervention.Id == "tweezers"));
    }
}
