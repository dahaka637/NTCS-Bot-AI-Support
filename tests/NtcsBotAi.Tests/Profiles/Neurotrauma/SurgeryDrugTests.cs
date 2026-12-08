using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

/// <summary>a analgesia da cirurgia não pode somar morfina à que os primeiros socorros acabaram de dar.</summary>
public static class SurgeryDrugTests
{
    private static string? Refusal(string item, PatientSnapshot s, DoseHistory h, double now) => DrugGuard.Refusal(Fx.Nt, item, s, Fx.Medic(), h, now);

    public static void Morphine_PendingDelivery_Refused()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "morphine", BodySite.Body, 20, 2, 0).Id, 0);
        Check.NotNull(Refusal("antidama1", Snap.Patient().At(5), h, 5));
    }

    public static void Morphine_Overdose_Refused() =>
        Check.NotNull(Refusal("antidama1", Snap.Patient().WithBody("opiateoverdose", 30).At(), new DoseHistory(), 0));

    public static void Morphine_Clean_Allowed() => Check.Null(Refusal("antidama1", Snap.Patient().At(), new DoseHistory(), 0));

    public static void Propofol_NotUsedByFirstAid_Allowed() => Check.Null(Refusal("propofol", Snap.Patient().At(), new DoseHistory(), 0));
}
