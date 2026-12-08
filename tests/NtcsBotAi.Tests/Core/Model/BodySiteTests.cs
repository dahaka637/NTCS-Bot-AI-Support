using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class BodySiteTests
{
    public static void Extremities_AreArmsAndLegs_AndBodyIsNotALimb()
    {
        Check.True(BodySite.LeftLeg.IsExtremity());
        Check.False(BodySite.Torso.IsExtremity());
        Check.True(BodySite.Torso.IsLimb());
        Check.False(BodySite.Body.IsLimb());
    }
}
