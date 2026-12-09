using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class SupplyTests
{
    public static void Reserve_ScalesWithCrew()
    {
        Check.Equal(2, SupplyPolicy.Reserve(SupplyClass.Lifesaving, 1));
        Check.Equal(2, SupplyPolicy.Reserve(SupplyClass.Lifesaving, 4));
        Check.Equal(3, SupplyPolicy.Reserve(SupplyClass.Lifesaving, 6));
        Check.Equal(5, SupplyPolicy.Reserve(SupplyClass.Lifesaving, 9));
        Check.Equal(1, SupplyPolicy.Reserve(SupplyClass.Standard, 1));
        Check.Equal(1, SupplyPolicy.Reserve(SupplyClass.Standard, 4));
        Check.Equal(2, SupplyPolicy.Reserve(SupplyClass.Standard, 5));
        Check.Equal(2, SupplyPolicy.Reserve(SupplyClass.Standard, 8));
    }

    public static void Tier_CriticalAtReserve_LowUpToTwice()
    {
        Check.Equal(SupplyTier.Critical, SupplyPolicy.TierOf(2, 2));
        Check.Equal(SupplyTier.Low, SupplyPolicy.TierOf(3, 2));
        Check.Equal(SupplyTier.Low, SupplyPolicy.TierOf(4, 2));
        Check.Equal(SupplyTier.Plenty, SupplyPolicy.TierOf(5, 2));
        Check.Equal(SupplyTier.Critical, SupplyPolicy.TierOf(0, 1));
    }

    public static void Price_LifesavingCostsMore_CriticalNever()
    {
        Check.Equal<float?>(15f, SupplyPolicy.PriceMinutes(SupplyClass.Lifesaving, SupplyTier.Plenty));
        Check.Equal<float?>(45f, SupplyPolicy.PriceMinutes(SupplyClass.Lifesaving, SupplyTier.Low));
        Check.Null(SupplyPolicy.PriceMinutes(SupplyClass.Lifesaving, SupplyTier.Critical));
        Check.Equal<float?>(5f, SupplyPolicy.PriceMinutes(SupplyClass.Standard, SupplyTier.Plenty));
        Check.Equal<float?>(15f, SupplyPolicy.PriceMinutes(SupplyClass.Standard, SupplyTier.Low));
        Check.Null(SupplyPolicy.PriceMinutes(SupplyClass.Standard, SupplyTier.Critical));
    }

    public static void PaysOff_PlayerBenefitCountsMore()
    {
        // 4 minutes saved: short of the 5-minute price for a bot, 6 minutes for a real player.
        Check.False(SupplyPolicy.PaysOff(240, player: false, SupplyClass.Standard, SupplyTier.Plenty));
        Check.True(SupplyPolicy.PaysOff(240, player: true, SupplyClass.Standard, SupplyTier.Plenty));
        Check.True(SupplyPolicy.PaysOff(300, player: false, SupplyClass.Standard, SupplyTier.Plenty));
        Check.False(SupplyPolicy.PaysOff(300, player: false, SupplyClass.Standard, SupplyTier.Low));
        Check.False(SupplyPolicy.PaysOff(100_000, player: true, SupplyClass.Standard, SupplyTier.Critical));
    }

    public static void ScarcityWeight_FallsWithTier() =>
        Check.True(SupplyPolicy.ScarcityWeight(SupplyTier.Plenty) > SupplyPolicy.ScarcityWeight(SupplyTier.Low)
            && SupplyPolicy.ScarcityWeight(SupplyTier.Low) > SupplyPolicy.ScarcityWeight(SupplyTier.Critical));

    public static void Board_WorsensAtOnce_ImprovesAfterOneExtraUnitHeld()
    {
        var board = new SupplyBoard();
        string[] items = ["ointment"];
        void Census(int count, double now) => board.Update(1, items, new Dictionary<string, int> { ["ointment"] = count }, 4, _ => SupplyClass.Standard, now);
        Census(5, 0);
        Check.Equal(SupplyTier.Plenty, board.Tier(1, "ointment"));
        Census(1, 1);
        Check.Equal(SupplyTier.Critical, board.Tier(1, "ointment"));
        // Back at the boundary (2 = low for reserve 1) without the extra unit: stays critical.
        Census(2, 2);
        Check.Equal(SupplyTier.Critical, board.Tier(1, "ointment"));
        // One unit beyond it: improves only after holding for the window.
        Census(3, 3);
        Census(3, 7);
        Check.Equal(SupplyTier.Critical, board.Tier(1, "ointment"));
        Census(3, 8);
        Check.Equal(SupplyTier.Low, board.Tier(1, "ointment"));
        Check.Equal(3, board.Count(1, "ointment"));
    }

    public static void Board_UnknownBeforeCensus_AndPerTeam()
    {
        var board = new SupplyBoard();
        Check.Null(board.Tier(1, "ointment"));
        board.Update(1, ["ointment"], new Dictionary<string, int>(), 4, _ => SupplyClass.Standard, 0);
        Check.Equal(SupplyTier.Critical, board.Tier(1, "ointment"));
        Check.Null(board.Tier(2, "ointment"));
    }
}
