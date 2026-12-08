using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class SurgeryTests
{
    private const BodySite Head = BodySite.Head, Torso = BodySite.Torso, Leg = BodySite.RightLeg;

    private static ProcedureDef Proc(string id) => Fx.Nt.FindProcedure(id) ?? throw new InvalidOperationException($"procedure missing: {id}");

    private static void Expect(string procedure, Snap patient, BodySite site, PlanKind kind, string? step)
    {
        var plan = ProcedurePlanner.Next(Proc(procedure), patient.At(), site);
        Check.Equal(kind, plan.Kind);
        Check.Equal(step, plan.Step?.Id);
    }

    // Opens the site with the given steps already mature (100).
    private static Snap Open(Snap s, BodySite site, params string[] stages)
    {
        foreach (var stage in stages) s.With(stage, site, 100);
        return s;
    }

    private static readonly string[] Retracted = ["surgeryincision", "clampedbleeding", "retractedskin"];

    private static Finding? Finding(Snap s, string condition) =>
        Assessor.Assess(s.At(), Fx.Nt.Conditions, null).Findings.FirstOrDefault(f => f.ConditionId == condition);

    public static void RepairArtery_WalksTheStages()
    {
        Snap Cut() => Snap.Patient().With("arterialcut", Leg, 50).With("tourniqueted", Leg, 100);
        Expect("repair_artery", Cut(), Leg, PlanKind.Step, "incise");
        Expect("repair_artery", Cut().With("surgeryincision", Leg, 40), Leg, PlanKind.Maturing, "clamp");
        Expect("repair_artery", Cut().With("surgeryincision", Leg, 100), Leg, PlanKind.Step, "clamp");
        Expect("repair_artery", Open(Cut(), Leg, "surgeryincision", "clampedbleeding"), Leg, PlanKind.Step, "retract");
        Expect("repair_artery", Open(Cut(), Leg, "surgeryincision", "clampedbleeding").With("retractedskin", Leg, 50), Leg, PlanKind.Maturing, "suture");
        Expect("repair_artery", Open(Cut(), Leg, Retracted), Leg, PlanKind.Step, "suture");
        // Repaired and still open: closes; closed and with no cut: done.
        Expect("repair_artery", Open(Snap.Patient(), Leg, Retracted), Leg, PlanKind.Step, "suture");
        Expect("repair_artery", Snap.Patient(), Leg, PlanKind.Done, null);
    }

    public static void VascularRepair_OnlyUnderTourniquet()
    {
        Check.Null(Finding(Snap.Patient().With("arterialcut", Leg, 50), "vascular_repair"));
        var f = Finding(Snap.Patient().With("arterialcut", Leg, 50).With("tourniqueted", Leg, 100), "vascular_repair")!;
        Check.Equal(Leg, f.Site);
        Check.True(f.Threat is >= 0.5f and < 0.8f);
    }

    public static void RepairCarotid_OperatesTheHead()
    {
        var f = Finding(Snap.Patient().WithBody("carotidarterialcut", 50), "carotid_cut")!;
        Check.Equal(Head, f.Site);
        Check.True(f.Threat >= 0.8f);
        Expect("repair_carotid", Snap.Patient().WithBody("carotidarterialcut", 50), Head, PlanKind.Step, "incise");
        Expect("repair_carotid", Open(Snap.Patient().WithBody("carotidarterialcut", 50), Head, Retracted), Head, PlanKind.Step, "suture");
    }

    public static void RepairAorta_OperatesTheTorso()
    {
        var f = Finding(Snap.Patient().WithBody("aorticrupture", 50), "aortic_rupture")!;
        Check.Equal(Torso, f.Site);
        Check.True(f.Threat >= 0.8f);
        Expect("repair_aorta", Open(Snap.Patient().WithBody("aorticrupture", 50), Torso, "surgeryincision"), Torso, PlanKind.Step, "clamp");
    }

    public static void InternalBleeding_FromThreshold()
    {
        Check.Null(Finding(Snap.Patient().WithBody("internalbleeding", 10), "internal_bleeding"));
        Expect("repair_internal_bleeding", Snap.Patient().WithBody("internalbleeding", 10), Torso, PlanKind.Done, null);
        Check.True(Finding(Snap.Patient().WithBody("internalbleeding", 30), "internal_bleeding")!.Threat is >= 0.5f and < 0.8f);
        Check.True(Finding(Snap.Patient().WithBody("internalbleeding", 50), "internal_bleeding")!.Threat >= 0.8f);
        Expect("repair_internal_bleeding", Snap.Patient().WithBody("internalbleeding", 30), Torso, PlanKind.Step, "incise");
    }

    public static void Osteosynthesis_Skull_WalksTheStages()
    {
        Snap Skull() => Snap.Patient().WithBody("fracturedskull", 100);
        Check.Equal(Head, Finding(Skull(), "skull_fracture")!.Site);
        Expect("osteosynthesis", Skull(), Head, PlanKind.Step, "incise");
        Expect("osteosynthesis", Open(Skull(), Head, Retracted), Head, PlanKind.Step, "drill");
        Expect("osteosynthesis", Open(Skull(), Head, Retracted).With("drilledbones", Head, 50), Head, PlanKind.Maturing, "implant");
        Expect("osteosynthesis", Open(Skull(), Head, [.. Retracted, "drilledbones"]), Head, PlanKind.Step, "implant");
        // The implants cured the fracture: closes.
        Expect("osteosynthesis", Open(Snap.Patient(), Head, Retracted), Head, PlanKind.Step, "suture");
    }

    public static void Osteosynthesis_IndicatedOnlyAtTheBrokenSite()
    {
        Expect("osteosynthesis", Snap.Patient().WithBody("fracturedribs", 100), Torso, PlanKind.Step, "incise");
        Expect("osteosynthesis", Snap.Patient().WithBody("fracturedribs", 100), Head, PlanKind.Done, null);
        Expect("osteosynthesis", Snap.Patient().WithBody("fracturedneck", 100), Head, PlanKind.Step, "incise");
        Expect("osteosynthesis", Snap.Patient().With("fracturedextremity", Leg, 100), Leg, PlanKind.Step, "incise");
        Expect("osteosynthesis", Snap.Patient().With("fracturedextremity", Leg, 100), BodySite.LeftLeg, PlanKind.Done, null);
    }

    public static void SpinalImplant_AfterRetraction()
    {
        Snap Spine() => Snap.Patient().WithBody("spinalcordinjury", 50);
        Check.Equal(Head, Finding(Spine(), "spinal_injury")!.Site);
        Expect("spinal_implant", Open(Spine(), Head, Retracted), Head, PlanKind.Step, "spinal_implant");
    }

    public static void RepairStroke_OperatesTheHead()
    {
        Check.Equal(Head, Finding(Snap.Patient().WithBody("stroke", 50), "stroke_surgical")!.Site);
        Expect("repair_stroke", Open(Snap.Patient().WithBody("stroke", 50), Head, Retracted), Head, PlanKind.Step, "suture");
    }

    public static void DrainChest_AfterTheNeedle()
    {
        Check.Null(Finding(Snap.Patient().WithBody("pneumothorax", 30), "drainage_needed"));
        Snap Needled() => Snap.Patient().WithBody("pneumothorax", 30).WithBody("needlec", 60);
        Check.Equal(Torso, Finding(Needled(), "drainage_needed")!.Site);
        Expect("drain_chest", Open(Needled(), Torso, Retracted), Torso, PlanKind.Step, "drain");
    }

    public static void OpenIncision_OnlyWhenNothingIndicated()
    {
        // In progress (fracture still there): not an abandoned incision.
        Check.Null(Finding(Open(Snap.Patient().WithBody("fracturedskull", 100), Head, "surgeryincision"), "open_incision"));
        var f = Finding(Open(Snap.Patient(), Head, "surgeryincision"), "open_incision")!;
        Check.Equal(Head, f.Site);
        Check.True(f.Threat >= 0.8f);
        Expect("close_incision", Open(Snap.Patient(), Head, "surgeryincision"), Head, PlanKind.Step, "suture");
        Expect("close_incision", Snap.Patient(), Head, PlanKind.Done, null);
    }

    public static void Necrosis_IndicatesAmputation()
    {
        Check.Null(Finding(Snap.Patient().With("gangrene", Leg, 30), "necrosis"));
        var f = Finding(Snap.Patient().With("gangrene", Leg, 55), "necrosis")!;
        Check.Equal(Leg, f.Site);
        Check.True(Proc("amputation").Irreversible);
        // Never outside an extremity (NT's saw cuts even the head).
        Check.Null(Finding(Snap.Patient().With("gangrene", Head, 80), "necrosis"));
        Expect("amputation", Snap.Patient().With("gangrene", Head, 80), Head, PlanKind.Done, null);
    }

    public static void Amputation_RepeatsSawUntil100()
    {
        Snap Rotten() => Open(Snap.Patient().With("gangrene", Leg, 60), Leg, Retracted);
        Expect("amputation", Rotten(), Leg, PlanKind.Step, "saw");
        Expect("amputation", Rotten().With("sawedbones", Leg, 62), Leg, PlanKind.Step, "saw");
        Expect("amputation", Rotten().With("sawedbones", Leg, 100), Leg, PlanKind.Step, "suture");
    }

    public static void Amputation_IsLong() => Check.True(Proc("amputation").ShockLoad > ProcedureSelector.AwakeShockLimit);

    public static void SutureAndDrain_NeedNoAnesthesia() =>
        Check.Equal("drain,suture", string.Join(",", Proc("drain_chest").Steps.Where(s => !s.NeedsAnesthesia).Select(s => s.Id)));

    public static void OpenLimbWithUntourniquetedCut_IsClosed()
    {
        // Open and the cut without a tourniquet: the repair is not indicated there; closes, and the tourniquet comes afterwards.
        var s = Open(Snap.Patient().With("arterialcut", Leg, 50), Leg, "surgeryincision");
        Check.NotNull(Finding(s, "open_incision"));
        Expect("repair_artery", s, Leg, PlanKind.Step, "suture");
    }

    public static void VascularRepair_IsShort() => Check.True(Proc("repair_artery").ShockLoad < ProcedureSelector.AwakeShockLimit);

    public static void Osteosynthesis_IsLong() => Check.True(Proc("osteosynthesis").ShockLoad > ProcedureSelector.AwakeShockLimit);

    public static void LifeSaving_OnlyTheBleedingRepairsAndTheClose()
    {
        var lifeSaving = Fx.Nt.Procedures.Where(p => p.LifeSaving).Select(p => p.Id).Order();
        Check.Equal("close_incision,repair_aorta,repair_artery,repair_carotid,repair_internal_bleeding", string.Join(",", lifeSaving));
    }

    public static void StageIds_AreTheNtSurgicalStages() =>
        Check.Equal("clampedbleeding,drilledbones,retractedskin,sawedbones,surgeryincision", string.Join(",", Fx.Nt.SurgicalStageIds.Order()));

    public static void Escalation_OnlyWhenOnlySurgeryTreats()
    {
        Check.NotNull(Fx.Sel(Snap.Patient().WithBody("aorticrupture", 50).At(), Fx.Medic()).Escalation);
        // The limb fracture has a cast: osteosynthesis is the alternative, not a notice.
        Check.Null(Fx.Sel(Snap.Patient().With("fracturedextremity", Leg, 100).At(), Fx.Medic(), Fx.InHand("gypsum")).Escalation);
    }

    public static void GenericEscalation_OnlyWithoutProcedure()
    {
        Check.Null(Finding(Snap.Patient().WithBody("aorticrupture", 50), "needs_surgery"));
        Check.NotNull(Finding(Snap.Patient().With("gangrene", Leg, 20), "needs_surgery"));
    }
}
