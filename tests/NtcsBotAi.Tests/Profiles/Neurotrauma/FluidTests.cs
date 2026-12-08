using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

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

    public static void HighBloodLoss_SalineWhenNoCompatibleBlood()
    {
        // With no compatible blood, saline holds the pressure (in NT, pressure < 70 feeds hypoxemia); with blood, blood comes first.
        var s = Snap.Patient().WithBody("bloodpressure", 40).WithBody("bloodloss", 60).At();
        Check.Equal("saline", Sel(s, Fx.Medic(), Fx.InHand("antibloodloss1")).Chosen?.Intervention.Id);
        Check.Equal("transfusion", Sel(s, Fx.Medic(), Fx.InHand("antibloodloss1"), Fx.InHand("antibloodloss2", 101)).Chosen?.Intervention.Id);
    }

    public static void NoPressureReading_IsNotLowPressure() =>
        Check.False(Assessor.Assess(Snap.Patient().WithBody("bloodloss", 5).At(), Fx.Nt.Conditions, null).Findings.Any(f => f.ConditionId == "low_pressure"));
}
