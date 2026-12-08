using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class PatientSnapshotTests
{
    public static void Get_ReturnsStrengthAtSite_AndZeroWhenAbsent()
    {
        var s = Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At();
        Check.Near(30, s.Get("bleeding", BodySite.LeftArm));
        Check.Near(0, s.Get("bleeding", BodySite.RightArm));
        Check.Near(0, s.Get("nonexistent", BodySite.Torso));
    }

    public static void Max_ReturnsHighestAcrossSites()
    {
        var s = Snap.Patient().With("bleeding", BodySite.LeftArm, 30).With("bleeding", BodySite.Head, 55).At();
        Check.Near(55, s.Max("bleeding"));
    }

    public static void SitesWith_ListsOnlySitesAboveMinimum()
    {
        var s = Snap.Patient().With("bleeding", BodySite.LeftArm, 30).With("bleeding", BodySite.Head, 0.005f).At();
        Check.Equal("LeftArm", string.Join(",", s.SitesWith("bleeding")));
    }

    public static void Body_ReadsTheWholeBodySite() =>
        Check.Near(40, Snap.Patient().WithBody("bloodloss", 40).At().Body("bloodloss"));
}
