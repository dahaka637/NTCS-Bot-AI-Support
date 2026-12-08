using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class MandateTests
{
    private static readonly NtcsBotAiOptions Opt = new();

    private static DutyState D(bool medic = false, bool order = false, bool wait = false, bool combat = false, bool danger = false, bool outside = false, bool suit = false)
        => new(medic, order, wait, combat, danger, true, outside, suit);

    public static void Medic_IsFull() => Check.Equal(Mandate.Full, MandatePolicy.For(D(medic: true), Opt));

    public static void RescueOrder_IsFull() => Check.Equal(Mandate.Full, MandatePolicy.For(D(order: true), Opt));

    public static void NonMedic_LifeSavingOnly() => Check.Equal(Mandate.LifeSavingOnly, MandatePolicy.For(D(), Opt));

    public static void InCombat_SelfOnly() => Check.Equal(Mandate.SelfOnly, MandatePolicy.For(D(combat: true), Opt));

    public static void WaitOrder_SelfOnly() => Check.Equal(Mandate.SelfOnly, MandatePolicy.For(D(medic: true, wait: true), Opt));

    public static void OutsideWithoutProtection_None() => Check.Equal(Mandate.None, MandatePolicy.For(D(medic: true, outside: true), Opt));

    public static void OutsideWithProtection_KeepsMandate() => Check.Equal(Mandate.Full, MandatePolicy.For(D(medic: true, outside: true, suit: true), Opt));
    public static void NonMedicOutsideWithProtection_None() => Check.Equal(Mandate.None, MandatePolicy.For(D(outside: true, suit: true), Opt));

    public static void NonMedicOutsideWithOrder_Full() => Check.Equal(Mandate.Full, MandatePolicy.For(D(order: true, outside: true, suit: true), Opt));


    public static void InDanger_None() => Check.Equal(Mandate.None, MandatePolicy.For(D(medic: true, danger: true), Opt));

    public static void NonMedicOptionOff_SelfOnly() => Check.Equal(Mandate.SelfOnly, MandatePolicy.For(D(), new NtcsBotAiOptions(NonMedicLifeSaving: false)));

    public static void SelfCareDisabled_SelfOnlyBecomesNone() => Check.Equal(Mandate.None, MandatePolicy.For(D(combat: true), new NtcsBotAiOptions(SelfCare: false)));
}
