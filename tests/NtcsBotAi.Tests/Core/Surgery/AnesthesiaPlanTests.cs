using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class AnesthesiaPlanTests
{
    private static readonly ISurgeryProfile Nt = Fx.Profile.Surgery!;

    private static AnesthesiaAction Plan(Snap s, bool unconscious = false, bool shortProcedure = false, bool anesthetic = false, bool analgesic = false,
        bool open = false) =>
        AnesthesiaPlan.Decide(Nt, s.At(), unconscious, shortProcedure, open, id => id == Nt.AnestheticItemId ? anesthetic : id == Nt.AnalgesicItemId && analgesic);

    public static void WokeUpOpenOnLongProcedure_Closes() =>
        Check.Equal(AnesthesiaAction.Close, Plan(Snap.Patient().WithBody("analgesia", 5), anesthetic: true, analgesic: true, open: true));

    public static void OpenShortWithoutAnalgesia_AnalgesicOrClose()
    {
        // When open, never waits for propofol to act (retracted skin adds shock): morphine, which acts in seconds, or closes.
        Check.Equal(AnesthesiaAction.GiveAnalgesic, Plan(Snap.Patient(), shortProcedure: true, anesthetic: true, analgesic: true, open: true));
        Check.Equal(AnesthesiaAction.Close, Plan(Snap.Patient(), shortProcedure: true, anesthetic: true, open: true));
    }

    public static void Unconscious_Ready() =>
        Check.Equal(AnesthesiaAction.Ready, Plan(Snap.Patient().WithBody("unconsciousness", 50), unconscious: true));

    public static void AwakeShortWithAnalgesia_Ready() =>
        Check.Equal(AnesthesiaAction.Ready, Plan(Snap.Patient().WithBody("analgesia", 5), shortProcedure: true));

    public static void AwakeShort_PrefersAnalgesicOverRarePropofol() =>
        Check.Equal(AnesthesiaAction.GiveAnalgesic, Plan(Snap.Patient(), shortProcedure: true, anesthetic: true, analgesic: true));

    public static void AwakeLong_NeedsAnesthetic()
    {
        Check.Equal(AnesthesiaAction.GiveAnesthetic, Plan(Snap.Patient().WithBody("analgesia", 5), anesthetic: true, analgesic: true));
        Check.Equal(AnesthesiaAction.Unavailable, Plan(Snap.Patient().WithBody("analgesia", 5), analgesic: true));
    }

    public static void AnesthesiaRising_Waits() =>
        Check.Equal(AnesthesiaAction.Wait, Plan(Snap.Patient().WithBody("anesthesia", 8).WithBody("analgesia", 5), anesthetic: true));

    public static void AnesthesiaSafe_Ready() =>
        Check.Equal(AnesthesiaAction.Ready, Plan(Snap.Patient().WithBody("anesthesia", 20).WithBody("analgesia", 5)));

    public static void NtSurgeryFacts()
    {
        Check.False(Nt.CanOperateOn(Snap.Patient().At()));
        Check.True(Nt.CanOperateOn(Snap.Patient().WithBody("analgesia", 1).At()));
        Check.True(Nt.CanOperateOn(Snap.Patient().WithBody("unconsciousness", 0.5f).At()));
        Check.Near(42, Nt.Shock(Snap.Patient().WithBody("traumaticshock", 42).At()));
    }

    // Just-given morphine still arriving is a wait, not a lack of anesthesia (the surgery neither closes nor switches drug).
    public static void JustMedicated_WaitsForEffect() =>
        Check.Equal(AnesthesiaAction.Wait, AnesthesiaPlan.Decide(Nt, Snap.Patient().At(), unconscious: false, shortProcedure: true, siteOpen: false, _ => false,
            medicating: true));
}
