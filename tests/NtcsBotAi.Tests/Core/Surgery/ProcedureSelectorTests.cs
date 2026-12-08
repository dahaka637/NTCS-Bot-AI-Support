using NtcsBotAi.Core;
using NtcsBotAi.Profiles.Neurotrauma;

namespace NtcsBotAi.Tests;

public static class ProcedureSelectorTests
{
    private const BodySite Arm = BodySite.LeftArm;

    private sealed class TestPack(IReadOnlyList<ConditionDef> conditions, IReadOnlyList<ProcedureDef> procedures, IReadOnlyList<string> stages) : IProtocolPack
    {
        public string Id => "test";
        public IReadOnlyList<ConditionDef> Conditions => conditions;
        public IReadOnlyList<InterventionDef> Interventions => [];
        public IReadOnlyList<ProcedureDef> Procedures => procedures;
        public IReadOnlyList<string> SurgicalStageIds => stages;
    }

    private static ProcedureStep Step(string id, StepAction action = StepAction.KitTool, float shock = 0, float harm = 0.1f) => new()
    {
        Id = id, Action = action, Tools = [id], RequiredSkill = 30, FailureHarm = harm, Done = (_, _) => false, ShockSeconds = shock,
    };

    private static ProcedureDef Proc(string id, bool lifeSaving = true, float shock = 10, params ProcedureStep[] extra) => new()
    {
        Id = id, Treats = ["cut"], Site = f => f.Site, RequiredAfflictionIds = ["cut"], LifeSaving = lifeSaving,
        Indicated = (p, s) => p.Get("cut", s) > 0, Open = (p, s) => p.Get("incision", s) > 0,
        Steps = [Step("advscalpel", shock: shock), .. extra, Step("suture", StepAction.Item)],
    };

    private static readonly ConditionDef Cut = new("cut", Tier.M, [Arm], ["cut"], (ctx, site) => ctx.Patient.Get("cut", site) > 0 ? 0.9f : 0);

    private static Catalog Cat(params ProcedureDef[] procedures) => Catalog.From([new TestPack([Cut], procedures, ["incision"])]);

    private static Assessment Hurt(bool unconscious = false)
    {
        var snap = Snap.Patient().With("cut", Arm, 50);
        return Assessor.Assess((unconscious ? snap.Unconscious() : snap).At(), [Cut], null);
    }

    private static SurgeryContext Ctx(bool allowed = true, bool port = true, bool kit = true, bool items = true, bool unconscious = false,
        bool anesthesia = false, bool propofol = false, bool analgesia = true, bool player = false) =>
        new(allowed, port, kit, _ => items, unconscious, anesthesia, propofol, analgesia, player);

    private static ProcedureSelection Pick(ProcedureDef procedure, SurgeryContext ctx, Assessment? a = null, float skill = 60) =>
        ProcedureSelector.Select(a ?? Hurt(), Fx.Medic(skill: skill), ctx, Cat(procedure));

    private static bool Rejected(ProcedureSelection s, string reason) => s.Chosen is null && s.Rejected.Any(r => r.Reason == reason);

    public static void NotAllowed_Rejected() => Check.True(Rejected(Pick(Proc("p"), Ctx(allowed: false)), "cannot operate"));

    public static void PortUnavailable_Rejected() => Check.True(Rejected(Pick(Proc("p"), Ctx(port: false)), "surgery unavailable"));

    public static void NoKit_Rejected() => Check.True(Rejected(Pick(Proc("p"), Ctx(kit: false)), "no surgical kit"));

    public static void MissingConsumable_Rejected() => Check.True(Rejected(Pick(Proc("p"), Ctx(items: false)), "no suture"));

    public static void RiskyStep_Rejected() =>
        Check.True(Rejected(Pick(Proc("p", extra: Step("advretractors", harm: 0.5f)), Ctx(unconscious: true), Hurt(true), skill: 10), "high failure risk"));

    public static void AwakePlayer_Rejected() => Check.True(Rejected(Pick(Proc("p"), Ctx(player: true)), "player awake"));

    public static void RecentlyFailed_Rejected() =>
        Check.True(Rejected(Pick(Proc("p"), Ctx() with { RecentlyFailed = id => id == "p" }), "failed recently"));

    public static void AwakeShortProcedure_SavesPropofol()
    {
        // Propofol is rare: the short procedure goes with analgesia even when propofol is available.
        var chosen = Pick(Proc("p", shock: 10), Ctx(propofol: true)).Chosen!;
        Check.True(chosen.NeedsAnalgesia);
        Check.False(chosen.NeedsPropofol);
    }

    private static Assessment OpenArm() => Assessor.Assess(Snap.Patient().With("cut", Arm, 50).With("incision", Arm, 100).Unconscious().At(), [Cut], null);

    public static void OpenAndCannotContinue_ClosesIfAllowed()
    {
        // The surgeon went down and whoever arrived cannot operate: closes (design §7.3), with the suture at hand.
        var chosen = Pick(Proc("p"), Ctx(allowed: false, unconscious: true) with { MayClose = true }, OpenArm()).Chosen!;
        Check.True(chosen.CloseOnly);
        Check.Equal(Arm, chosen.Site);
    }

    public static void OpenButMayNotClose_Rejected()
    {
        Check.True(Rejected(Pick(Proc("p"), Ctx(allowed: false, unconscious: true), OpenArm()), "cannot operate"));
        Check.True(Rejected(Pick(Proc("p"), Ctx(allowed: false, unconscious: true, items: false) with { MayClose = true }, OpenArm()), "cannot operate"));
    }

    public static void ClosedPatient_NeverEmergencyClose() =>
        Check.True(Rejected(Pick(Proc("p"), Ctx(allowed: false, unconscious: true) with { MayClose = true }, Hurt(true)), "cannot operate"));

    public static void CloseOnly_GoesBeforeEqualFirstAid()
    {
        var close = Pick(Proc("p", lifeSaving: false), Ctx(allowed: false, unconscious: true) with { MayClose = true }, OpenArm()).Chosen!;
        var stable = Assessor.Assess(Snap.Patient().With("bleeding", BodySite.RightArm, 30).At(), Fx.Nt.Conditions, null);
        var bandage = TreatmentSelector.Select(stable, Fx.Medic(), [Fx.InHand("antibleeding1")], new DoseHistory(), 0, null, Fx.Nt);
        Check.True(ProcedureSelector.ShouldOperateNow(OpenArm(), bandage, close));
    }

    public static void AnesthesiaRising_NoPropofolNeeded()
    {
        // Propofol is already acting: does not request another; the step waits for the anesthesia to reach the safe level.
        var chosen = Pick(Proc("p", shock: 15), Ctx() with { AnesthesiaRising = true }).Chosen;
        Check.NotNull(chosen);
        Check.False(chosen!.NeedsPropofol);
    }

    private static readonly ConditionDef MildCut = new("cut", Tier.O, [Arm], ["cut"], (ctx, site) => ctx.Patient.Get("cut", site) > 0 ? 0.4f : 0);

    public static void OpenRestorativeUnstable_ClosesInsteadOfWaiting()
    {
        // Open, restorative, and the immediate patient with no first aid: closes instead of leaving it open waiting.
        var ctx = Ctx(unconscious: true) with { MayClose = true };
        var choice = Pick(Proc("p", lifeSaving: false), ctx, OpenArm()).Chosen!;
        var none = new Selection(null, [], []);
        Check.False(ProcedureSelector.ShouldOperateNow(OpenArm(), none, choice));
        Check.True(ProcedureSelector.Now(OpenArm(), none, choice, ctx)!.CloseOnly);
    }

    public static void OpenRestorativeStable_Resumes()
    {
        var ctx = Ctx(unconscious: true) with { MayClose = true };
        var stable = Assessor.Assess(Snap.Patient().With("cut", Arm, 50).With("incision", Arm, 100).Unconscious().At(), [MildCut], null);
        var choice = Pick(Proc("p", lifeSaving: false), ctx, stable).Chosen!;
        Check.False(ProcedureSelector.Now(stable, new Selection(null, [], []), choice, ctx)!.CloseOnly);
    }

    public static void ClosedRestorativeUnstable_Waits()
    {
        var ctx = Ctx(unconscious: true) with { MayClose = true };
        var choice = Pick(Proc("p", lifeSaving: false), ctx, Hurt(true)).Chosen!;
        Check.Null(ProcedureSelector.Now(Hurt(true), new Selection(null, [], []), choice, ctx));
    }

    public static void UnconsciousPatient_NoAnesthesiaNeeded()
    {
        var chosen = Pick(Proc("p", shock: 20), Ctx(unconscious: true), Hurt(true)).Chosen!;
        Check.False(chosen.NeedsPropofol);
        Check.False(chosen.NeedsAnalgesia);
    }

    public static void AwakeShortProcedure_Analgesia() => Check.True(Pick(Proc("p", shock: 10), Ctx()).Chosen!.NeedsAnalgesia);

    public static void AwakeLongProcedure_NeedsPropofol()
    {
        // 15 s of shock → load 30, above the limit of 25 with the patient conscious.
        Check.True(Rejected(Pick(Proc("p", shock: 15), Ctx()), "needs propofol"));
        Check.True(Pick(Proc("p", shock: 15), Ctx(propofol: true)).Chosen!.NeedsPropofol);
    }

    public static void LifeSaving_OperatesWhenNoHigherFirstAid()
    {
        var choice = Pick(Proc("p"), Ctx(unconscious: true), Hurt(true)).Chosen!;
        var bleeding = Assessor.Assess(Snap.Patient().With("bleeding", BodySite.RightArm, 30).At(), Fx.Nt.Conditions, null);
        var lower = TreatmentSelector.Select(bleeding, Fx.Medic(), [Fx.InHand("antibleeding1")], new DoseHistory(), 0, null, Fx.Nt);
        Check.True(ProcedureSelector.ShouldOperateNow(Hurt(true), lower, choice));
        var arterial = Assessor.Assess(Snap.Patient().With("arterialcut", BodySite.RightLeg, 50).At(), Fx.Nt.Conditions, null);
        var higher = TreatmentSelector.Select(arterial, Fx.Medic(), [Fx.InHand("tourniquet")], new DoseHistory(), 0, null, Fx.Nt);
        var mild = choice with { Finding = choice.Finding with { Threat = 0.6f } };
        Check.False(ProcedureSelector.ShouldOperateNow(Hurt(true), higher, mild));
    }

    public static void LifeSaving_TieGoesToFirstAid()
    {
        // Tourniquet and repair with the same threat: the tourniquet takes seconds and comes before opening.
        var choice = Pick(Proc("p"), Ctx(unconscious: true), Hurt(true)).Chosen!;
        var aorta = choice with { Finding = choice.Finding with { Threat = 0.95f } };
        var arterial = Assessor.Assess(Snap.Patient().With("arterialcut", BodySite.RightLeg, 50).At(), Fx.Nt.Conditions, null);
        var tourniquet = TreatmentSelector.Select(arterial, Fx.Medic(), [Fx.InHand("tourniquet")], new DoseHistory(), 0, null, Fx.Nt);
        Check.False(ProcedureSelector.ShouldOperateNow(Hurt(true), tourniquet, aorta));
        // Blood loss (0.9) below the aorta (0.95): the surgery treats the cause first.
        var loss = Assessor.Assess(Snap.Patient().WithBody("bloodloss", 50).At(), Fx.Nt.Conditions, null);
        var transfusion = TreatmentSelector.Select(loss, Fx.Medic(), [Fx.InHand("antibloodloss2")], new DoseHistory(), 0, null, Fx.Nt);
        Check.NotNull(transfusion.Chosen);
        Check.True(ProcedureSelector.ShouldOperateNow(Hurt(true), transfusion, aorta));
    }

    public static void FirstAidAboutToAct_SurgeryWaits()
    {
        var choice = Pick(Proc("p"), Ctx(unconscious: true), Hurt(true)).Chosen!;
        Check.False(ProcedureSelector.ShouldOperateNow(Hurt(true), new Selection(null, [], [], Waiting: true), choice));
    }

    public static void Restorative_WaitsForStability()
    {
        var choice = Pick(Proc("p", lifeSaving: false), Ctx(unconscious: true), Hurt(true)).Chosen! with { Finding = new Finding("cut", Tier.O, Arm, 0.4f) };
        var unstable = Assessor.Assess(Snap.Patient().With("arterialcut", BodySite.RightLeg, 50).At(), Fx.Nt.Conditions, null);
        var firstAid = TreatmentSelector.Select(unstable, Fx.Medic(), [Fx.InHand("tourniquet")], new DoseHistory(), 0, null, Fx.Nt);
        Check.False(ProcedureSelector.ShouldOperateNow(unstable, firstAid, choice));
        var stable = Assessor.Assess(Snap.Patient().At(), Fx.Nt.Conditions, null);
        Check.True(ProcedureSelector.ShouldOperateNow(stable, new Selection(null, [], []), choice));
    }

    public static void Catalog_DuplicateProcedureId_Throws()
    {
        var threw = false;
        try { Catalog.From([new TestPack([Cut], [Proc("x"), Proc("x")], [])]); }
        catch (InvalidOperationException) { threw = true; }
        Check.True(threw);
    }

    public static void Validate_DisablesProcedureWithMissingAffliction()
    {
        var validated = Cat(Proc("p")).Validate(a => a != "cut", _ => true, out var report);
        Check.True(validated.Procedures.Count == 0 && report.DisabledInterventions.Contains("p"));
    }

    public static void OpenSite_BlocksFirstAid()
    {
        // Surgical step open on the left arm: the bandage there is refused; on the right, it is not.
        var catalog = Catalog.From([new HemorrhagePack(), new TestPack([], [], ["surgeryincision"])]);
        var s = Snap.Patient().With("bleeding", Arm, 30).With("bleeding", BodySite.RightArm, 30).With("surgeryincision", Arm, 50).At();
        var r = TreatmentSelector.Select(Assessor.Assess(s, catalog.Conditions, null), Fx.Medic(), [Fx.InHand("antibleeding1")], new DoseHistory(), 0, null, catalog);
        Check.True(r.Rejected.Contains(("bandage", "surgery in progress at the site")));
        Check.Equal(BodySite.RightArm, r.Chosen!.Site);
    }
}
