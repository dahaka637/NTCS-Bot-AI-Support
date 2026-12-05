using BotMedic.Core;

namespace BotMedic.Tests;

public static class FailureMemoryTests
{
    public static void UnreachableItem_IsScopedPerMedic()
    {
        var m = new FailureMemory();
        m.Remember(FailureMemory.UnreachableItem(1, 500), 0, 30);
        Check.True(m.Has(FailureMemory.UnreachableItem(1, 500), 1));
        Check.False(m.Has(FailureMemory.UnreachableItem(2, 500), 1));
    }

    public static void ForgottenAfterTtl()
    {
        var m = new FailureMemory();
        var k = FailureMemory.Unreachable(1, 9);
        m.Remember(k, 0, 30);
        Check.False(m.Has(k, 30.1));
    }
}
