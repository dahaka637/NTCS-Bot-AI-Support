using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class MaintenanceTests
{
    public static void TourniquetNotRemoved_WhileArterialCutPresent()
    {
        var s = Snap.Patient().With("arterialcut", BodySite.LeftArm, 30).With("tourniqueted", BodySite.LeftArm, 100).At();
        Check.False(Sel(s, Fx.Medic(), Fx.InHand("traumashears")).Ranked.Any(c => c.Intervention.Id == "remove_tourniquet"));
    }

    public static void TourniquetRemoved_AfterRepair()
    {
        var s = Snap.Patient().With("tourniqueted", BodySite.LeftArm, 100).At();
        Check.Equal("remove_tourniquet", Sel(s, Fx.Medic(), Fx.InHand("traumashears")).Chosen!.Intervention.Id);
    }

    public static void TourniquetNotRemoved_ThroughPlasterCast()
    {
        var s = Snap.Patient().With("tourniqueted", BodySite.LeftArm, 100).With("plastercast", BodySite.LeftArm, 100).At();
        Check.True(Sel(s, Fx.Medic(), Fx.InHand("traumashears")).Rejected.Any(x => x.Id == "remove_tourniquet"));
    }

    public static void DirtyBandage_ReplacedByNewBandage()
    {
        var s = Snap.Patient().With("bandageddirty", BodySite.RightLeg, 30).At();
        Check.Equal("rebandage", Sel(s, Fx.Medic(), Fx.InHand("antibleeding1"), Fx.InHand("traumashears")).Chosen!.Intervention.Id);
    }

    public static void SprayWithoutAntiseptic_IsRejected() =>
        Check.True(Sel(Snap.Patient().With("infectedwound", BodySite.LeftArm, 30).At(), Fx.Medic(), Fx.InHand("antisepticspray")).Rejected.Any(x => x.Id == "ointment_infection"));

    public static void ArterialCutUnderTourniquet_ProducesEscalation()
    {
        var s = Snap.Patient().With("arterialcut", BodySite.LeftArm, 30).With("tourniqueted", BodySite.LeftArm, 100).At();
        Check.NotNull(Sel(s, Fx.Medic()).Escalation);
    }

    public static void HealthyPatient_HasNoEscalation() => Check.Null(Sel(Snap.Patient().At(), Fx.Medic()).Escalation);
}
