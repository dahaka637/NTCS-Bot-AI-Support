using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class PriorityTests
{
    private static PriorityInput P(Mandate m = Mandate.Full, TriageCategory c = TriageCategory.Immediate, bool self = false, bool work = true,
        bool order = false, float orderPrio = 0, bool medic = true, bool yield = false, bool outsideUnprot = false)
        => new(m, c, self, work, order, orderPrio, medic, yield, outsideUnprot);

    public static void SelfImmediate_Is90() => Check.Near(90, PriorityPolicy.For(P(self: true)));

    public static void OpenSurgery_PriorityAtLeast80()
    {
        // Paciente aberto pela sessão: acima das ordens (60 a 70), abaixo do perigo real (100).
        Check.Near(80, PriorityPolicy.For(P(c: TriageCategory.Minor) with { PatientOpen = true }));
        Check.Near(80, PriorityPolicy.For(P(c: TriageCategory.Minor, order: true, orderPrio: 70) with { PatientOpen = true }));
        Check.Near(85, PriorityPolicy.For(P() with { PatientOpen = true }));
    }

    public static void OpenSurgery_DoesNotRaiseNone() => Check.Near(0, PriorityPolicy.For(P(work: false) with { PatientOpen = true }));

    public static void OtherImmediate_Medic_Is85_AboveFindSafety80() => Check.Near(85, PriorityPolicy.For(P()));

    public static void OtherImmediate_NonMedic_Is75() => Check.Near(75, PriorityPolicy.For(P(m: Mandate.LifeSavingOnly, medic: false)));

    public static void NoExecutableWork_IsZero() => Check.Near(0, PriorityPolicy.For(P(work: false)));

    public static void YieldToOrderInstance_IsZero() => Check.Near(0, PriorityPolicy.For(P(yield: true)));

    public static void OutsideUnprotected_IsZero() => Check.Near(0, PriorityPolicy.For(P(outsideUnprot: true)));

    public static void LifeSavingOnly_IgnoresDelayed() => Check.Near(0, PriorityPolicy.For(P(m: Mandate.LifeSavingOnly, c: TriageCategory.Delayed, medic: false)));

    public static void SelfOnly_IgnoresOthers() => Check.Near(0, PriorityPolicy.For(P(m: Mandate.SelfOnly)));

    public static void Order_UsesMaxOfOrderAndComputed()
    {
        Check.Near(65, PriorityPolicy.For(P(c: TriageCategory.Urgent, order: true, orderPrio: 62)));
        Check.Near(85, PriorityPolicy.For(P(order: true, orderPrio: 65)));
    }

    public static void SelfUrgent_Is65() => Check.Near(65, PriorityPolicy.For(P(self: true, c: TriageCategory.Urgent)));

    public static void SelfMinor_IsZero() => Check.Near(0, PriorityPolicy.For(P(self: true, c: TriageCategory.Minor)));

    public static void Operational_Is45() => Check.Near(45, PriorityPolicy.For(P(c: TriageCategory.Delayed)));

    public static void Maintenance_Is20_OnlyWithFullMandate()
    {
        Check.Near(20, PriorityPolicy.For(P(c: TriageCategory.Minor)));
        Check.Near(0, PriorityPolicy.For(P(m: Mandate.LifeSavingOnly, c: TriageCategory.Minor, medic: false)));
    }
}
