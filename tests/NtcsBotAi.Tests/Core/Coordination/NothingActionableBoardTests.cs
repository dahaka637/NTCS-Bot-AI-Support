using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class NothingActionableBoardTests
{
    public static void ExcludesSameOrSlightlyHigherSkill_UntilTtl()
    {
        var b = new NothingActionableBoard();
        b.Mark(10, 45, 0);
        Check.True(b.Excludes(10, 30, 1));
        Check.True(b.Excludes(10, 55, 1));
        Check.False(b.Excludes(10, 56, 1));
        Check.False(b.Excludes(10, 30, NothingActionableBoard.TtlSeconds + 0.1));
        Check.False(b.Excludes(11, 30, 1));
    }

    public static void KeepsHighestSkill_WhileValid()
    {
        var b = new NothingActionableBoard();
        b.Mark(10, 60, 0);
        b.Mark(10, 20, 5);
        Check.True(b.Excludes(10, 65, 6));
    }

    public static void Forget_Clears()
    {
        var b = new NothingActionableBoard();
        b.Mark(10, 45, 0);
        b.Forget(10);
        Check.False(b.Excludes(10, 30, 1));
    }

    // Medic A found no tourniquet because the only one is with medic B; the mark must not exclude B.
    public static void MissingItem_OtherMedicCarriesIt_NotExcluded()
    {
        var b = new NothingActionableBoard();
        b.Mark(10, 45, 0, ["tourniquet"]);
        Check.False(b.Excludes(10, 45, 1, id => id == "tourniquet"));
        Check.True(b.Excludes(10, 45, 1, _ => false));
    }
}
