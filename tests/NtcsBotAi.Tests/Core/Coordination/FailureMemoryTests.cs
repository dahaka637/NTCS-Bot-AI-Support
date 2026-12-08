using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class FailureMemoryTests
{
    public static void UnreachableItem_IsScopedPerMedic()
    {
        var m = new FailureMemory();
        m.Remember(FailureMemory.UnreachableItem(1, 500), 0, 30);
        Check.True(m.Has(FailureMemory.UnreachableItem(1, 500), 1));
        Check.False(m.Has(FailureMemory.UnreachableItem(2, 500), 1));
    }

    public static void FailedProcedure_IsScopedByPatientAndProcedure()
    {
        var memory = new FailureMemory();
        memory.Remember(FailureMemory.FailedProcedure(7, "repair_aorta"), 0, FailureMemory.ProcedureTtlSeconds);
        Check.True(memory.Has(FailureMemory.FailedProcedure(7, "repair_aorta"), 1));
        Check.False(memory.Has(FailureMemory.FailedProcedure(7, "osteosynthesis"), 1));
        Check.False(memory.Has(FailureMemory.FailedProcedure(8, "repair_aorta"), 1));
    }

    public static void FailedProcedure_ForTheRound_NeverExpires()
    {
        var memory = new FailureMemory();
        memory.Remember(FailureMemory.FailedProcedure(7, "repair_aorta"), 0, FailureMemory.ForTheRound);
        Check.True(memory.Has(FailureMemory.FailedProcedure(7, "repair_aorta"), 1e9));
    }

    public static void ForgottenAfterTtl()
    {
        var m = new FailureMemory();
        var k = FailureMemory.Unreachable(1, 9);
        m.Remember(k, 0, 30);
        Check.False(m.Has(k, 30.1));
    }

    public static void ForgetPatient_ClearsOnlyThatKindAndPatient()
    {
        var m = new FailureMemory();
        m.Remember(FailureMemory.NothingActionable(1, 10), 0, 10);
        m.Remember(FailureMemory.NothingActionable(2, 10), 0, 10);
        m.Remember(FailureMemory.NothingActionable(1, 11), 0, 10);
        m.Remember(FailureMemory.Unreachable(1, 10), 0, 30);
        m.ForgetPatient(FailureKind.NothingActionable, 10);
        Check.False(m.Has(FailureMemory.NothingActionable(1, 10), 1));
        Check.False(m.Has(FailureMemory.NothingActionable(2, 10), 1));
        Check.True(m.Has(FailureMemory.NothingActionable(1, 11), 1));
        Check.True(m.Has(FailureMemory.Unreachable(1, 10), 1));
    }
}
