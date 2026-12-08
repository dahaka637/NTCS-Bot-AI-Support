using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class DoseHistoryTests
{
    public static void Recorded_NotTriggered_BecomesUncertain_AfterBound()
    {
        var h = new DoseHistory();
        h.Record(9, 1, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.ExpireUnresolved(8.1, 8);
        Check.Equal(ExecutionState.Uncertain, h.For(9)[0].State);
    }

    public static void Triggered_WithDelivery_KeepsExposurePendingUntilEnd()
    {
        var h = new DoseHistory();
        var t = h.Record(9, 1, "saline", BodySite.Body, 10, 2, 0);
        h.MarkTriggered(t.Id, 0);
        Check.True(h.ExposurePending(9, "saline", 11.9));
        Check.False(h.ExposurePending(9, "saline", 12.1));
    }

    public static void LockedOut_DuringRedoseWindow()
    {
        var h = new DoseHistory();
        var t = h.Record(9, 1, "adrenaline", BodySite.Body, 0, 2, 0);
        h.MarkTriggered(t.Id, 0);
        Check.True(h.IsLockedOut(9, "adrenaline", BodySite.Body, 60, 30));
        Check.False(h.IsLockedOut(9, "adrenaline", BodySite.Body, 60, 62.1));
    }

    public static void Uncertain_LocksOutConservatively()
    {
        var h = new DoseHistory();
        h.Record(9, 1, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.ExpireUnresolved(9, 8);
        Check.True(h.IsLockedOut(9, "bandage", BodySite.LeftArm, 0, 20));
    }

    public static void Uncertain_WithDelivery_NeverDropsExposureProtection()
    {
        var h = new DoseHistory();
        h.Record(9, 1, "saline", BodySite.Body, 10, 2, 0);
        h.ExpireUnresolved(9, 8);
        Check.True(h.IsLockedOut(9, "saline", BodySite.Body, 0, 29.9));
        Check.False(h.IsLockedOut(9, "saline", BodySite.Body, 0, 30.1));
    }

    public static void LockOut_IsPerSite()
    {
        var h = new DoseHistory();
        var t = h.Record(9, 1, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.MarkTriggered(t.Id, 0);
        Check.False(h.IsLockedOut(9, "bandage", BodySite.RightArm, 6, 1));
    }

    public static void RecentFailures_CountsOnlyInsideWindow()
    {
        var h = new DoseHistory();
        h.MarkFailed(h.Record(9, 1, "suture", BodySite.LeftArm, 0, 2, 0).Id, 1);
        h.MarkFailed(h.Record(9, 1, "suture", BodySite.LeftArm, 0, 2, 50).Id, 51);
        Check.Equal(1, h.RecentFailures(9, "suture", BodySite.LeftArm, 60, 30));
    }

    public static void ConsecutiveUncertain_CountsDistinctPatients()
    {
        var h = new DoseHistory();
        h.Record(1, 7, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.Record(1, 7, "bandage", BodySite.RightArm, 0, 2, 0);
        h.Record(2, 7, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.ExpireUnresolved(9, 8);
        Check.Equal(2, h.ConsecutiveUncertainPatients(_ => true));
        Check.Equal(0, h.ConsecutiveUncertainPatients(id => id != "bandage"));
    }

    public static void ConsecutiveUncertain_ResetsOnTriggered()
    {
        var h = new DoseHistory();
        h.Record(1, 7, "bandage", BodySite.LeftArm, 0, 2, 0);
        h.ExpireUnresolved(9, 8);
        h.MarkTriggered(h.Record(2, 7, "bandage", BodySite.LeftArm, 0, 2, 10).Id, 10);
        Check.Equal(0, h.ConsecutiveUncertainPatients(_ => true));
    }
}
