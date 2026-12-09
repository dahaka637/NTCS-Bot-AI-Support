using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

/// <summary>Supply conservation with the NT profile (ADR-0022): the observation rules, the selection and dispatch views.</summary>
public static class ConservationTests
{
    private static ObservationRule Rule(string condition) => Nt.Observations.Single(o => o.ConditionId == condition);

    /// <summary>A patient otherwise well: pressure, immunity, no hypoxemia (NT always reports pressure and immunity).</summary>
    private static Snap Well(int id = 1) => Snap.Patient(id).WithBody("bloodpressure", 100).WithBody("immunity", 100);

    private static ObservationVerdict Verdict(string condition, PatientSnapshot patient, BodySite site, PatientSnapshot? previous = null,
        bool player = false, int episodes = 1) =>
        Rule(condition).Check(new ObservationContext(patient, previous, player, (_, _) => episodes), site);

    // --- burn ---

    public static void Burn_SmallOnAWellPatient_Enters()
    {
        var v = Verdict("burn", Well().With("burn", BodySite.LeftArm, 4).At(), BodySite.LeftArm);
        Check.True(v.Enter && v.Stay, v.Failure);
    }

    public static void Burn_Hysteresis_EntersAt5_StaysBelow8()
    {
        var six = Verdict("burn", Well().With("burn", BodySite.LeftArm, 6).At(), BodySite.LeftArm);
        Check.True(!six.Enter && six.Stay);
        var eight = Verdict("burn", Well().With("burn", BodySite.LeftArm, 8).At(), BodySite.LeftArm);
        Check.False(eight.Stay);
    }

    public static void Burn_OtherWoundsOnTheLimbFeedTheInfection()
    {
        // 3/100 + 6/200 = 0.06 per second: above half of the clearance.
        var v = Verdict("burn", Well().With("burn", BodySite.LeftArm, 3).With("lacerations", BodySite.LeftArm, 6).At(), BodySite.LeftArm);
        Check.False(v.Enter);
        Check.True(v.Failure!.Contains("infection input"));
    }

    public static void Burn_NotObserved_WhenTheBodyCannotCope()
    {
        Check.False(Verdict("burn", Well().With("burn", BodySite.LeftArm, 4).With("bandageddirty", BodySite.LeftArm, 20).At(), BodySite.LeftArm).Stay);
        Check.False(Verdict("burn", Snap.Patient().WithBody("bloodpressure", 100).WithBody("immunity", 85).With("burn", BodySite.LeftArm, 4).At(),
            BodySite.LeftArm).Enter);
        // Missing readings are unknown, never safe.
        Check.False(Verdict("burn", Snap.Patient().WithBody("bloodpressure", 100).With("burn", BodySite.LeftArm, 4).At(), BodySite.LeftArm).Stay);
        Check.False(Verdict("burn", Snap.Patient().WithBody("immunity", 100).With("burn", BodySite.LeftArm, 4).At(), BodySite.LeftArm).Stay);
        Check.False(Verdict("burn", Well().WithBody("sepsis", 5).With("burn", BodySite.LeftArm, 4).At(), BodySite.LeftArm).Stay);
        Check.False(Verdict("burn", Well().Unconscious().With("burn", BodySite.LeftArm, 4).At(), BodySite.LeftArm).Stay);
        Check.False(Verdict("burn", Well().WithBody("hypoxemia", 5).With("burn", BodySite.LeftArm, 4).At(), BodySite.LeftArm).Stay);
    }

    public static void Burn_RecoveryFromNtRates()
    {
        // Burn 5 at immunity 100: 150 s untreated (I/3000 per second), 5 / (1/30 + 0.12) with ointment.
        var r = Rule("burn").Recovery(new ObservationContext(Well().With("burn", BodySite.LeftArm, 5).At(), null, false, (_, _) => 0), BodySite.LeftArm)!.Value;
        Check.Near(150, r.Untreated, 0.01f);
        Check.Near(5 / (100f / 3000 + 0.12f), r.Treated, 0.01f);
    }

    // --- foreign body ---

    public static void ForeignBody_SmallOneComesOut()
    {
        var small = Well().With("foreignbody", BodySite.RightArm, 8).With("gunshotwound", BodySite.RightArm, 1).At();
        Check.True(Verdict("foreign_body", small, BodySite.RightArm).Enter);
        var deep = Well().With("foreignbody", BodySite.RightArm, 12).With("gunshotwound", BodySite.RightArm, 1).At();
        Check.False(Verdict("foreign_body", deep, BodySite.RightArm).Stay);
    }

    // --- bleeding ---

    public static void Bleeding_TwoSmallClottingBleeds_Enter()
    {
        var before = Well().With("bleeding", BodySite.LeftArm, 2).With("bleeding", BodySite.RightLeg, 2).At(0);
        var now = Well().With("bleeding", BodySite.LeftArm, 2).With("bleeding", BodySite.RightLeg, 2).At(0.5);
        Check.True(Verdict("limb_bleeding", now, BodySite.LeftArm, before).Enter);
    }

    public static void Bleeding_NotObserved_WhenItWouldStillCostBlood()
    {
        // A single bleed of 4 still costs 16/12 of blood loss before it stops.
        var four = Well().With("bleeding", BodySite.LeftArm, 4).At(0.5);
        Check.False(Verdict("limb_bleeding", four, BodySite.LeftArm, Well().With("bleeding", BodySite.LeftArm, 4).At(0)).Enter);
    }

    public static void Bleeding_NeedsClottingATrendAndLittleBloodLost()
    {
        PatientSnapshot Before(Snap s) => s.With("bleeding", BodySite.LeftArm, 3).At(0);
        Check.False(Verdict("limb_bleeding", Well().WithBody("liverdamage", 10).With("bleeding", BodySite.LeftArm, 3).At(0.5), BodySite.LeftArm,
            Before(Well())).Stay);
        Check.False(Verdict("limb_bleeding", Well().WithBody("afstreptokinase", 1).With("bleeding", BodySite.LeftArm, 3).At(0.5), BodySite.LeftArm,
            Before(Well())).Stay);
        Check.False(Verdict("limb_bleeding", Well().With("bleeding", BodySite.LeftArm, 3).At(0.5), BodySite.LeftArm).Enter);
        Check.False(Verdict("limb_bleeding", Well().With("bleeding", BodySite.LeftArm, 3.2f).At(0.5), BodySite.LeftArm, Before(Well())).Enter);
        Check.False(Verdict("limb_bleeding", Well().WithBody("bloodloss", 11).With("bleeding", BodySite.LeftArm, 3).At(0.5), BodySite.LeftArm,
            Before(Well())).Enter);
        Check.False(Verdict("limb_bleeding", Well().With("arterialcut", BodySite.RightLeg, 5).With("bleeding", BodySite.LeftArm, 3).At(0.5),
            BodySite.LeftArm, Before(Well())).Stay);
    }

    // --- blood loss ---

    public static void BloodLoss_MildWithoutBleeding_Enters_UntilThirty()
    {
        Check.True(Verdict("blood_loss", Well().WithBody("bloodloss", 20).At(), BodySite.Body).Enter);
        var high = Verdict("blood_loss", Well().WithBody("bloodloss", 27).At(), BodySite.Body);
        Check.True(!high.Enter && high.Stay);
        Check.False(Verdict("blood_loss", Well().WithBody("bloodloss", 30).At(), BodySite.Body).Stay);
    }

    public static void BloodLoss_NotObserved_WhileBleedingOrPropped()
    {
        Check.False(Verdict("blood_loss", Well().WithBody("bloodloss", 20).With("bleeding", BodySite.LeftArm, 1.5f).At(), BodySite.Body).Enter);
        Check.False(Verdict("blood_loss", Well().WithBody("bloodloss", 20).WithBody("afsaline", 5).At(), BodySite.Body).Stay);
        Check.False(Verdict("blood_loss", Snap.Patient().WithBody("bloodpressure", 72).WithBody("immunity", 100).WithBody("bloodloss", 20).At(),
            BodySite.Body).Enter);
    }

    // --- pain ---

    public static void Pain_IsolatedFlare_Enters_RepeatedDoesNot()
    {
        var pain = Well().WithBody("severepain", 2).At();
        Check.True(Verdict("severe_pain", pain, BodySite.Body, episodes: 1).Enter);
        Check.False(Verdict("severe_pain", pain, BodySite.Body, episodes: 2).Stay);
        Check.False(Verdict("severe_pain", Well().WithBody("severepain", 2).WithBody("stun", 3).At(), BodySite.Body).Stay);
    }

    public static void Pain_PlayersHaveALongerWindow()
    {
        var pain = Well().WithBody("severepain", 2).At();
        double asked = 0;
        Rule("severe_pain").Check(new ObservationContext(pain, null, IsPlayer: true, (_, window) => { asked = window; return 1; }), BodySite.Body);
        Check.Equal(30.0, asked);
        Rule("severe_pain").Check(new ObservationContext(pain, null, IsPlayer: false, (_, window) => { asked = window; return 1; }), BodySite.Body);
        Check.Equal(10.0, asked);
    }

    // --- selection and dispatch ---

    private static ConservationInput Input(PatientSnapshot patient, ObservationStatus status, string condition, BodySite site, float saved = 0,
        SupplyTier? tier = SupplyTier.Plenty, bool player = false, bool optional = true) =>
        new(new Dictionary<(string, BodySite), ObservationState> { [(condition, site)] = new(condition, site, status, 0, "test", saved) },
            _ => tier, player, optional);

    private static Selection Select(PatientSnapshot s, ConservationInput? input, params ItemOption[] items) =>
        TreatmentSelector.Select(Assessor.Assess(s, Nt.Conditions, null), Fx.Medic(), items, new DoseHistory(), 0, null, Nt, conservation: input);

    public static void Selector_ObservedBurn_GetsNoOintment()
    {
        var s = Well().With("burn", BodySite.LeftArm, 4).At();
        Check.Equal("ointment", Select(s, null, Fx.InHand("ointment")).Chosen?.Intervention.Id);
        var held = Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 117), Fx.InHand("ointment"));
        Check.Null(held.Chosen);
        Check.True(held.Rejected.Any(r => r.Id == "ointment" && r.Reason.StartsWith("observing")));
        var pending = Select(s, Input(s, ObservationStatus.Pending, "burn", BodySite.LeftArm), Fx.InHand("ointment"));
        Check.True(pending.Rejected.Any(r => r.Reason.StartsWith("observation pending")));
    }

    public static void Selector_OptionalTreatment_OnlyWhenItPaysOff()
    {
        var s = Well().With("burn", BodySite.LeftArm, 7).At();
        // ~3.5 minutes saved: short of the standard price (5) for a bot, enough for a real player (×1.5).
        Check.Null(Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 210), Fx.InHand("ointment")).Chosen);
        Check.Equal("ointment", Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 210, player: true), Fx.InHand("ointment"))
            .Chosen?.Intervention.Id);
        // Not with stock low, nor with someone else waiting, nor before the census.
        Check.Null(Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 210, player: true, tier: SupplyTier.Low),
            Fx.InHand("ointment")).Chosen);
        Check.Null(Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 210, player: true, optional: false),
            Fx.InHand("ointment")).Chosen);
        Check.Null(Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 210, player: true, tier: null),
            Fx.InHand("ointment")).Chosen);
    }

    public static void Selector_LifeThreatsAreNeverHeldBack()
    {
        var s = Well().With("burn", BodySite.LeftArm, 4).With("arterialcut", BodySite.RightLeg, 50).At();
        var r = Select(s, Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm), Fx.InHand("ointment"), Fx.InHand("tourniquet", 101));
        Check.Equal("tourniquet", r.Chosen?.Intervention.Id);
    }

    public static void Selector_PendingDoesNotCancelTheChoiceInProgress()
    {
        var s = Well().With("burn", BodySite.LeftArm, 4).At();
        var a = Assessor.Assess(s, Nt.Conditions, null);
        var first = TreatmentSelector.Select(a, Fx.Medic(), [Fx.InHand("ointment")], new DoseHistory(), 0, null, Nt).Chosen!;
        var again = TreatmentSelector.Select(a, Fx.Medic(), [Fx.InHand("ointment")], new DoseHistory(), 0, first, Nt,
            conservation: Input(s, ObservationStatus.Pending, "burn", BodySite.LeftArm));
        Check.Equal("ointment", again.Chosen?.Intervention.Id);
    }

    public static void Selector_ScarceConsumableLosesGroundInTheLowBand()
    {
        // Bleeding 20 (threat 0.33): plastiseal is better, unless it is the last ones and bandages are plenty.
        var s = Well().With("bleeding", BodySite.LeftArm, 20).At();
        Check.Equal("plastiseal", Select(s, null, Fx.InHand("antibleeding2"), Fx.InHand("antibleeding1", 101)).Chosen?.Intervention.Id);
        var input = new ConservationInput(new Dictionary<(string, BodySite), ObservationState>(),
            id => id == "antibleeding2" ? SupplyTier.Critical : SupplyTier.Plenty, false, true);
        Check.Equal("bandage", Select(s, input, Fx.InHand("antibleeding2"), Fx.InHand("antibleeding1", 101)).Chosen?.Intervention.Id);
    }

    public static void Dispatch_LeavesHeldFindingsOut()
    {
        var s = Well().With("burn", BodySite.LeftArm, 4).With("fracturedextremity", BodySite.RightLeg, 60).At();
        var a = Assessor.Assess(s, Nt.Conditions, null);
        var observed = Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm).Observations;
        var view = ConservationPolicy.ForDispatch(a, observed, (_, _) => false)!.Value;
        Check.Equal(TriageCategory.Urgent, view.Category);
        Check.Near(0.5f, view.MaxThreat);
        Check.False(view.OptionalOnly);
    }

    public static void Dispatch_OnlyObserved_NothingOrOptional()
    {
        var s = Well().With("burn", BodySite.LeftArm, 4).At();
        var a = Assessor.Assess(s, Nt.Conditions, null);
        var observed = Input(s, ObservationStatus.Observing, "burn", BodySite.LeftArm, saved: 400).Observations;
        Check.Null(ConservationPolicy.ForDispatch(a, observed, (_, _) => false));
        Check.True(ConservationPolicy.ForDispatch(a, observed, (_, _) => true)!.Value.OptionalOnly);
        var treating = Nt.Interventions.Where(i => i.Treats.Contains("burn"));
        Check.True(ConservationPolicy.OptionalPaysOff(observed.Values.Single(), false, treating, _ => SupplyTier.Plenty));
        Check.False(ConservationPolicy.OptionalPaysOff(observed.Values.Single(), false, treating, _ => SupplyTier.Critical));
    }

    public static void Catalog_SupplyClasses()
    {
        foreach (var id in new[] { "ointment", "morphine", "gypsum", "tweezers", "ointment_infection" })
            Check.Equal(SupplyClass.Standard, Nt.Find(id)!.Supply, id);
        foreach (var id in new[] { "tourniquet", "bandage", "transfusion", "adrenaline", "naloxone" })
            Check.Equal(SupplyClass.Lifesaving, Nt.Find(id)!.Supply, id);
        Check.Equal(5, Nt.Observations.Count);
    }

    public static void Board_WithNtRules_ObservesASmallBurnAfterTheWindow()
    {
        var board = new ObservationBoard();
        PatientSnapshot At(double t) => Well().With("burn", BodySite.LeftArm, 4).At(t);
        board.Update(Assessor.Assess(At(0), Nt.Conditions, null), null, false, Nt.Observations, 0);
        board.Update(Assessor.Assess(At(10), Nt.Conditions, null), At(0), false, Nt.Observations, 10);
        var state = board.Of(1)[("burn", BodySite.LeftArm)];
        Check.Equal(ObservationStatus.Observing, state.Status);
        // Burn 4 at immunity 100: 120 s untreated, ~26 s with ointment.
        Check.Near(120 - 4 / (100f / 3000 + 0.12f), state.SavedSeconds, 0.01f);
    }
}
