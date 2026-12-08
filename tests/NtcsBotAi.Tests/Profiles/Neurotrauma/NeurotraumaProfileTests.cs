using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class NeurotraumaProfileTests
{
    public static void PackIds_MapToGroups()
    {
        Check.Equal(BloodGroup.ONeg, Fx.Profile.BloodGroupOfItem("antibloodloss2"));
        Check.Equal(BloodGroup.ABPos, Fx.Profile.BloodGroupOfItem("bloodpackab_positive"));
        Check.Equal(BloodGroup.OPos, Fx.Profile.BloodGroupOfItem("bloodpacko_positive"));
        Check.Null(Fx.Profile.BloodGroupOfItem("tourniquet"));
    }

    public static void AfflictionIds_MapToGroups() => Check.Equal(BloodGroup.ONeg, Fx.Profile.BloodGroupOfAffliction("o_negative"));

    public static void ContaminationTags_Recognized()
    {
        Check.True(Fx.Profile.IsContaminationTag("acid:4"));
        Check.True(Fx.Profile.IsContaminationTag("sepsis"));
        Check.False(Fx.Profile.IsContaminationTag("oxygentank"));
    }
}
