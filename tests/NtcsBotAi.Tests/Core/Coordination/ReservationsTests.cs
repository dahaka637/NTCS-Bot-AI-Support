using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class ReservationsTests
{
    public static void ReservedItem_IsReservedForOthers_NotForOwner()
    {
        var r = new Reservations();
        var a = new AssignmentKey(1, 9);
        var b = new AssignmentKey(2, 8);
        Check.True(r.TryReserve(500, a, 0));
        Check.False(r.TryReserve(500, b, 1));
        Check.True(r.IsReservedByOther(500, b, 1));
        Check.False(r.IsReservedByOther(500, a, 1));
    }

    public static void ReleaseAll_FreesItems()
    {
        var r = new Reservations();
        var a = new AssignmentKey(1, 9);
        r.TryReserve(500, a, 0);
        r.ReleaseAll(a);
        Check.Null(r.ReservedBy(500, 1));
    }

    public static void ExpiresAfterTtl()
    {
        var r = new Reservations();
        r.TryReserve(500, new(1, 9), 0);
        Check.Null(r.ReservedBy(500, 60.1));
    }
}
