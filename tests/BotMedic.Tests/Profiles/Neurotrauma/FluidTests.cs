using BotMedic.Core;
using static BotMedic.Tests.Fx;

namespace BotMedic.Tests;

public static class FluidTests
{
    public static void HighAcidosis_PrefersRinger()
    {
        var s = Snap.Patient().WithBody("bloodpressure", 60).WithBody("acidosis", 30).At();
        Check.Equal("ringer", Sel(s, Fx.Medic(), Fx.InHand("antibloodloss1"), Fx.InHand("ringerssolution")).Chosen!.Intervention.Id);
    }

    public static void Restricted_RejectsProcessingDependentFluids()
    {
        var s = Snap.Patient().WithBody("bloodpressure", 60).At();
        Check.True(Sel(s, Fx.Medic(restricted: true), Fx.InHand("antibloodloss1")).Rejected.Any(x => x.Id == "saline"));
    }

    public static void NoPressureReading_IsNotLowPressure() =>
        Check.False(Assessor.Assess(Snap.Patient().WithBody("bloodloss", 5).At(), Fx.Nt.Conditions, null).Findings.Any(f => f.ConditionId == "low_pressure"));
}
