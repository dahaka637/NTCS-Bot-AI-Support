using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class ProcedurePlannerTests
{
    private const BodySite Arm = BodySite.LeftArm;

    private static ProcedureStep S(string id, Func<PatientSnapshot, BodySite, bool> done, Func<PatientSnapshot, BodySite, bool>? ready = null,
        bool repeat = false, float shock = 0) => new()
    {
        Id = id, Action = StepAction.KitTool, Tools = [id], RequiredSkill = 30, FailureHarm = 0.1f,
        Done = done, Ready = ready ?? ((_, _) => true), Repeat = repeat, ShockSeconds = shock,
    };

    // Fictional recipe: open (incision → hemostat → retract), repair and close with the suture.
    private static readonly ProcedureDef Repair = new()
    {
        Id = "repair", Treats = ["cut"], Site = f => f.Site, RequiredAfflictionIds = [],
        Indicated = (p, s) => p.Get("cut", s) > 0,
        Open = (p, s) => p.Get("incision", s) > 0 || p.Get("clamp", s) > 0 || p.Get("retract", s) > 0,
        Steps =
        [
            S("incise", (p, s) => p.Get("incision", s) >= 1),
            S("clamp", (p, s) => p.Get("clamp", s) >= 1, (p, s) => p.Get("incision", s) >= 99),
            S("retract", (p, s) => p.Get("retract", s) >= 1, (p, s) => p.Get("clamp", s) >= 99, shock: 10),
            S("suture", (_, _) => false, (p, s) => p.Get("retract", s) >= 99),
        ],
    };

    // The saw repeats until the bone reaches 100.
    private static readonly ProcedureDef Saw = Repair with
    {
        Id = "saw",
        Steps = [S("saw", (p, s) => p.Get("sawed", s) >= 100, repeat: true, shock: 10), S("suture", (_, _) => false)],
    };

    private static PlanState Plan(ProcedureDef procedure, Snap patient) => ProcedurePlanner.Next(procedure, patient.At(), Arm);

    public static void NotIndicatedAndClosed_IsDone() =>
        Check.Equal(PlanKind.Done, Plan(Repair, Snap.Patient()).Kind);

    public static void FreshPatient_FirstStep() =>
        Check.Equal("incise", Plan(Repair, Snap.Patient().With("cut", Arm, 50)).Step?.Id);

    public static void PreviousStageNotMature_Maturing()
    {
        var state = Plan(Repair, Snap.Patient().With("cut", Arm, 50).With("incision", Arm, 40));
        Check.Equal(PlanKind.Maturing, state.Kind);
        Check.Equal("clamp", state.Step?.Id);
    }

    public static void MidProcedure_ResumesWhereLeft()
    {
        // Another surgeon finds the incision and the hemostat ready: continues with the third step.
        var state = Plan(Repair, Snap.Patient().With("cut", Arm, 50).With("incision", Arm, 100).With("clamp", Arm, 100));
        Check.Equal(PlanKind.Step, state.Kind);
        Check.Equal("retract", state.Step?.Id);
    }

    public static void RepeatStep_StaysUntilDone() =>
        Check.Equal("saw", Plan(Saw, Snap.Patient().With("cut", Arm, 50).With("sawed", Arm, 60)).Step?.Id);

    public static void ResolvedButOpen_Closes()
    {
        var state = Plan(Repair, Snap.Patient().With("incision", Arm, 100).With("retract", Arm, 100));
        Check.Equal(PlanKind.Step, state.Kind);
        Check.Equal("suture", state.Step?.Id);
    }

    private static readonly ProcedureDef SawWithProgress = Saw with
    {
        Steps = [S("saw", (p, s) => p.Get("sawed", s) >= 100, repeat: true, shock: 10) with { Progress = (p, s) => p.Get("sawed", s) }, S("suture", (_, _) => false)],
    };

    public static void TookEffect_PlanMovedOn()
    {
        var acted = Repair.Steps[0];
        var after = Snap.Patient().With("cut", Arm, 50).With("incision", Arm, 30).At();
        Check.True(ProcedurePlanner.TookEffect(acted, 0, ProcedurePlanner.Next(Repair, after, Arm), after, Arm));
    }

    public static void TookEffect_SameStepWithoutProgress_IsNoEffect()
    {
        var acted = Repair.Steps[0];
        var after = Snap.Patient().With("cut", Arm, 50).At();
        Check.False(ProcedurePlanner.TookEffect(acted, 0, ProcedurePlanner.Next(Repair, after, Arm), after, Arm));
    }

    public static void TookEffect_RepeatStepProgressed()
    {
        // The saw adds with each use: the same step again, but further along, counts as an effect.
        var acted = SawWithProgress.Steps[0];
        var after = Snap.Patient().With("cut", Arm, 50).With("sawed", Arm, 62).At();
        var plan = ProcedurePlanner.Next(SawWithProgress, after, Arm);
        Check.Equal("saw", plan.Step?.Id);
        Check.True(ProcedurePlanner.TookEffect(acted, 31, plan, after, Arm));
        Check.False(ProcedurePlanner.TookEffect(acted, 62, plan, after, Arm));
    }

    public static void ClosedWithoutCure_OnlyAfterOpening()
    {
        var stillCut = Snap.Patient().With("cut", Arm, 50).At();
        Check.True(ProcedurePlanner.ClosedWithoutCure(Repair, stillCut, Arm, wasOpen: true));
        Check.False(ProcedurePlanner.ClosedWithoutCure(Repair, stillCut, Arm, wasOpen: false));
        Check.False(ProcedurePlanner.ClosedWithoutCure(Repair, Snap.Patient().At(), Arm, wasOpen: true));
        Check.False(ProcedurePlanner.ClosedWithoutCure(Repair, Snap.Patient().With("cut", Arm, 50).With("incision", Arm, 50).At(), Arm, wasOpen: true));
    }

    public static void ShockLoad_SumsShockSeconds() =>
        Check.Near(34, (Repair with { Steps = [S("a", (_, _) => false, shock: 10), S("b", (_, _) => false, shock: 7)] }).ShockLoad);

    public static void Close_IsTheLastStep() => Check.Equal("suture", ProcedurePlanner.Close(Repair).Id);
}
