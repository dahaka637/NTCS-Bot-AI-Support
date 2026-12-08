using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

/// <summary>Affliction audit: husk, poisons, radiation and sepsis had no treatment at all (the base-game AI does not act under NT).</summary>
public static class ToxicologyTests
{
    private static TriageCategory Category(PatientSnapshot s) => Assessor.Assess(s, Fx.Nt.Conditions, null).Category;

    public static void HuskInfection_Calyxanide()
    {
        var s = Snap.Patient().WithBody("huskinfection", 60).At();
        Check.Equal(TriageCategory.Urgent, Category(s));
        Check.Equal("calyxanide", Sel(s, Fx.Medic(), Fx.InHand("calyxanide")).Chosen?.Intervention.Id);
    }

    public static void Cyanide_AntidoteImmediate()
    {
        var s = Snap.Patient().WithBody("cyanidepoisoning", 60).At();
        Check.Equal(TriageCategory.Immediate, Category(s));
        Check.Equal("cyanide_antidote", Sel(s, Fx.Medic(), Fx.InHand("cyanideantidote")).Chosen?.Intervention.Id);
    }

    public static void EachPoison_HasItsAntidote()
    {
        foreach (var (poison, antidote) in new[] { ("sufforinpoisoning", "sufforinantidote"), ("morbusinepoisoning", "morbusineantidote"),
                     ("deliriuminepoisoning", "deliriumineantidote") })
            Check.Equal(antidote, Sel(Snap.Patient().WithBody(poison, 60).At(), Fx.Medic(), Fx.InHand(antidote)).Chosen?.Item?.ItemId);
    }

    public static void Radiation_Antirad() =>
        Check.Equal("antirad", Sel(Snap.Patient().WithBody("radiationsickness", 120).At(), Fx.Medic(), Fx.InHand("antirad")).Chosen?.Intervention.Id);

    public static void Sepsis_Antibiotics_NotWhileActing()
    {
        Check.Equal("antibiotics", Sel(Snap.Patient().WithBody("sepsis", 30).At(), Fx.Medic(), Fx.InHand("antibiotics")).Chosen?.Intervention.Id);
        Check.Null(Sel(Snap.Patient().WithBody("sepsis", 30).WithBody("afantibiotics", 20).At(), Fx.Medic(), Fx.InHand("antibiotics")).Chosen);
    }

    // Above 50 the ointment does not work and NT calls for surgery: the severe burn becomes a notice, never vanishing from the assessment.
    public static void SevereBurn_Escalates() =>
        Check.NotNull(Sel(Snap.Patient().With("burn", BodySite.LeftArm, 60).At(), Fx.Medic(), Fx.InHand("ointment")).Escalation);
}
