using NtcsBotAi.Core;

namespace NtcsBotAi.Profiles.Neurotrauma;

/// <summary>
/// Cirurgia, fases A e B (desenho da cirurgia §5; pesquisa/04): os achados que só a cirurgia resolve e as receitas que os resolvem.
/// O andamento vem das etapas do NT no local operado, então qualquer cirurgião retoma de onde o outro parou.
/// </summary>
public sealed class SurgeryPack : IProtocolPack
{
    /// <summary>A etapa existe: a ferramenta agiu (o NT soma 1 + habilidade/2).</summary>
    private const float Started = 1;

    /// <summary>Pinça, afastadores, broca, implantes, dreno e a sutura que repara exigem a etapa anterior ≥ 99 (pesquisa/04 §3–§4).</summary>
    private const float Mature = 99;

    /// <summary>A sutura e o dreno só curam afecção com força ≥ 1 (<c>HF.HasAffliction(…, 1)</c>).</summary>
    private const float Present = 1;

    /// <summary>Sangramento interno que indica cirurgia (03 §10) e o que já ameaça a vida.</summary>
    private const float InternalBleedingIndication = 20;
    private const float InternalBleedingSevere = 40;

    /// <summary>Agulha de descompressão em uso (o limiar do pacote de via aérea).</summary>
    private const float NeedleActive = 20;

    /// <summary>Gangrena que indica amputação: necrose, de 15 a 25 de vitalidade por membro (desenho §10).</summary>
    private const float NecroticGangrene = 50;

    /// <summary>Osso serrado em que a sutura amputa o membro (pesquisa/04 §4).</summary>
    private const float Sawn = 100;

    // Ameaças (03 §7): aorta e carótida sangram 8 por dentro e 4 de perda a cada 1 a 3 s; incisão largada sangra e dá choque.
    private const float LethalBleed = 0.95f;
    private const float SevereBleed = 0.85f;
    private const float AbandonedIncision = 0.85f;
    private const float UrgentRepair = 0.6f;
    private const float SkullFracture = 0.5f;
    private const float SpinalInjury = 0.4f;
    private const float NeckFracture = 0.3f;
    private const float DrainNeeded = 0.3f;
    private const float RibFracture = 0.25f;
    private const float Necrosis = 0.4f;

    // Segundos de choque previsto com o paciente acordado (desenho §7.1): a pele afastada amadurecendo, a broca e cada consumível
    // aplicado com a pele afastada.
    private const float RetractShock = 10;
    private const float DrillShock = 7;
    private const float SawShock = 10;
    private const float ConsumableShock = 3;

    private static readonly BodySite[] Extremities = [BodySite.LeftArm, BodySite.RightArm, BodySite.LeftLeg, BodySite.RightLeg];
    private static readonly BodySite[] Limbs = [BodySite.Head, BodySite.Torso, .. Extremities];
    private static readonly string[] Stages = [NtIds.SurgeryIncision, NtIds.ClampedBleeding, NtIds.RetractedSkin, NtIds.DrilledBones, NtIds.SawedBones];

    public string Id => "surgery";

    public IReadOnlyList<string> SurgicalStageIds => Stages;

    public IReadOnlyList<InterventionDef> Interventions => [];

    public IReadOnlyList<ProcedureDef> Procedures => All;

    public IReadOnlyList<ConditionDef> Conditions { get; } =
    [
        new("aortic_rupture", Tier.C, [BodySite.Torso], [NtIds.AorticRupture], (ctx, _) => Aorta(ctx.Patient) ? LethalBleed : 0),
        new("internal_bleeding", Tier.C, [BodySite.Torso], [NtIds.InternalBleeding], (ctx, _) =>
            ctx.Patient.Max(NtIds.InternalBleeding) is var v && v >= InternalBleedingIndication ? v >= InternalBleedingSevere ? SevereBleed : UrgentRepair : 0),
        new("carotid_cut", Tier.M, [BodySite.Head], [NtIds.CarotidArterialCut], (ctx, _) => Carotid(ctx.Patient) ? LethalBleed : 0),
        // Torniquete segurando o corte: sem reparo, o membro necrosa.
        new("vascular_repair", Tier.M, Extremities, [NtIds.ArterialCut, NtIds.Tourniqueted], (ctx, site) =>
            ArteryUnderTourniquet(ctx.Patient, site) ? UrgentRepair : 0),
        new("skull_fracture", Tier.D, [BodySite.Head], [NtIds.FracturedSkull], (ctx, _) => ctx.Patient.Max(NtIds.FracturedSkull) >= Present ? SkullFracture : 0),
        new("neck_fracture_surgical", Tier.D, [BodySite.Head], [NtIds.FracturedNeck], (ctx, _) => ctx.Patient.Max(NtIds.FracturedNeck) >= Present ? NeckFracture : 0),
        new("rib_fracture_surgical", Tier.O, [BodySite.Torso], [NtIds.FracturedRibs], (ctx, _) => ctx.Patient.Max(NtIds.FracturedRibs) >= Present ? RibFracture : 0),
        new("spinal_injury", Tier.D, [BodySite.Head], [NtIds.SpinalCordInjury], (ctx, _) => Spinal(ctx.Patient) ? SpinalInjury : 0),
        new("stroke_surgical", Tier.D, [BodySite.Head], [NtIds.Stroke], (ctx, _) => Stroke(ctx.Patient) ? UrgentRepair : 0),
        // Membro necrosado: amputar evita perder mais vitalidade (fase B, irreversível; o desenho exige a indicação).
        new("necrosis", Tier.O, Extremities, [NtIds.Gangrene], (ctx, site) => Necrotic(ctx.Patient, site) ? Necrosis : 0),
        new("drainage_needed", Tier.R, [BodySite.Torso], [NtIds.NeedleCatheter, NtIds.Pneumothorax, NtIds.Tamponade], (ctx, _) => NeedsDrain(ctx.Patient) ? DrainNeeded : 0),
        // Aberto sem nada a operar ali: o cirurgião caiu depois do reparo, ou um jogador largou a cirurgia. Só fechar.
        new("open_incision", Tier.M, Limbs, Stages, (ctx, site) =>
            Opened(ctx.Patient, site) && !All.Any(p => p.Indicated(ctx.Patient, site)) ? AbandonedIncision : 0),
    ];

    // Falhas (pesquisa/04 §3–§4): bisturi sangra +15 e lacera +10; afastadores, dano interno +10; broca, queimadura +12 e dano +10;
    // implantes, sangramento e dano +5; sutura, dano interno +6. A pinça e o dreno não testam habilidade.
    private static readonly ProcedureStep Incise = new()
    {
        Id = "incise", Action = StepAction.KitTool, Tools = [NtIds.AdvScalpel], RequiredSkill = 30, FailureHarm = 0.3f,
        Done = (p, s) => p.Get(NtIds.SurgeryIncision, s) >= Started,
    };

    private static readonly ProcedureStep Clamp = new()
    {
        Id = "clamp", Action = StepAction.KitTool, Tools = [NtIds.AdvHemostat], RequiredSkill = 0, FailureHarm = 0,
        Done = (p, s) => p.Get(NtIds.ClampedBleeding, s) >= Started, Ready = (p, s) => p.Get(NtIds.SurgeryIncision, s) >= Mature,
    };

    private static readonly ProcedureStep Retract = new()
    {
        Id = "retract", Action = StepAction.KitTool, Tools = [NtIds.AdvRetractors], RequiredSkill = 30, FailureHarm = 0.2f,
        Done = (p, s) => p.Get(NtIds.RetractedSkin, s) >= Started, Ready = (p, s) => p.Get(NtIds.ClampedBleeding, s) >= Mature,
        ShockSeconds = RetractShock,
    };

    private static readonly ProcedureStep Drill = new()
    {
        Id = "drill", Action = StepAction.KitTool, Tools = [NtIds.SurgicalDrill], RequiredSkill = 45, FailureHarm = 0.3f,
        Done = (p, s) => p.Get(NtIds.DrilledBones, s) >= Started, Ready = Retracted, ShockSeconds = DrillShock,
    };

    // A serra não amadurece: cada uso soma 1 + habilidade/2 até 100, e a sutura então amputa. Nunca no tronco.
    private static readonly ProcedureStep Saw = new()
    {
        Id = "saw", Action = StepAction.KitTool, Tools = [NtIds.SurgerySaw], RequiredSkill = 50, FailureHarm = 0.3f,
        Done = (p, s) => p.Get(NtIds.SawedBones, s) >= Sawn, Ready = Retracted, Repeat = true, Progress = (p, s) => p.Get(NtIds.SawedBones, s),
        ShockSeconds = SawShock,
    };

    // Implantes, implante espinhal e dreno não têm "feito" próprio: curam a indicação, e então o planejador fecha.
    private static readonly ProcedureStep Implant = new()
    {
        Id = "implant", Action = StepAction.Item, Tools = [NtIds.OsteosynthesisImplants], RequiredSkill = 45, FailureHarm = 0.15f,
        Done = Never, Ready = (p, s) => p.Get(NtIds.DrilledBones, s) >= Mature, ShockSeconds = ConsumableShock,
    };

    private static readonly ProcedureStep SpinalImplant = new()
    {
        Id = "spinal_implant", Action = StepAction.Item, Tools = [NtIds.SpinalImplant], RequiredSkill = 45, FailureHarm = 0.15f,
        Done = Never, Ready = Retracted, ShockSeconds = ConsumableShock,
    };

    private static readonly ProcedureStep Drain = new()
    {
        Id = "drain", Action = StepAction.Item, Tools = [NtIds.Drainage], RequiredSkill = 0, FailureHarm = 0,
        Done = Never, Ready = Retracted, ShockSeconds = ConsumableShock, NeedsAnesthesia = false,
    };

    // Fecha tudo; com a pele afastada madura, também repara o que a sutura cura (pesquisa/04 §4). Sutura e dreno não pedem o
    // paciente operável no NT: fechar nunca espera anestesia.
    private static readonly ProcedureStep Suture = new()
    {
        Id = "suture", Action = StepAction.Item, Tools = [NtIds.Suture], RequiredSkill = 30, FailureHarm = 0.2f,
        Done = Never, Ready = Retracted, NeedsAnesthesia = false,
    };

    private static readonly ProcedureStep[] Opening = [Incise, Clamp, Retract];

    private static readonly ProcedureDef[] All =
    [
        Repair("repair_artery", "vascular_repair", ArteryUnderTourniquet, [NtIds.ArterialCut, NtIds.Tourniqueted], lifeSaving: true),
        Repair("repair_carotid", "carotid_cut", At(BodySite.Head, Carotid), [NtIds.CarotidArterialCut], lifeSaving: true),
        Repair("repair_aorta", "aortic_rupture", At(BodySite.Torso, Aorta), [NtIds.AorticRupture], lifeSaving: true),
        Repair("repair_internal_bleeding", "internal_bleeding", At(BodySite.Torso, InternalBleeding), [NtIds.InternalBleeding], lifeSaving: true),
        Repair("repair_stroke", "stroke_surgical", At(BodySite.Head, Stroke), [NtIds.Stroke], lifeSaving: false),
        new()
        {
            Id = "osteosynthesis", Treats = ["fractured_extremity", "skull_fracture", "neck_fracture_surgical", "rib_fracture_surgical"],
            Site = f => f.Site, Indicated = Fractured, Open = Opened, Steps = [.. Opening, Drill, Implant, Suture],
            RequiredAfflictionIds = [NtIds.FracturedExtremity, NtIds.FracturedSkull, NtIds.FracturedNeck, NtIds.FracturedRibs, .. Stages],
        },
        new()
        {
            Id = "spinal_implant", Treats = ["spinal_injury"], Site = f => f.Site, Indicated = At(BodySite.Head, Spinal), Open = Opened,
            Steps = [.. Opening, SpinalImplant, Suture], RequiredAfflictionIds = [NtIds.SpinalCordInjury, .. Stages],
        },
        new()
        {
            Id = "drain_chest", Treats = ["drainage_needed"], Site = f => f.Site, Indicated = At(BodySite.Torso, NeedsDrain), Open = Opened,
            Steps = [.. Opening, Drain, Suture], RequiredAfflictionIds = [NtIds.NeedleCatheter, NtIds.Pneumothorax, NtIds.Tamponade, .. Stages],
        },
        new()
        {
            Id = "amputation", Treats = ["necrosis"], Site = f => f.Site, Irreversible = true, Indicated = Necrotic, Open = Opened,
            Steps = [.. Opening, Saw, Suture], RequiredAfflictionIds = [NtIds.Gangrene, .. Stages],
        },
        new()
        {
            Id = "close_incision", Treats = ["open_incision"], Site = f => f.Site, LifeSaving = true, Indicated = Never, Open = Opened,
            Steps = [Suture], RequiredAfflictionIds = Stages,
        },
    ];

    /// <summary>Abrir → sutura com a pele afastada madura, que repara e fecha.</summary>
    private static ProcedureDef Repair(string id, string treats, Func<PatientSnapshot, BodySite, bool> indicated, string[] afflictions, bool lifeSaving) => new()
    {
        Id = id, Treats = [treats], Site = f => f.Site, LifeSaving = lifeSaving, Indicated = indicated, Open = Opened,
        Steps = [.. Opening, Suture], RequiredAfflictionIds = [.. afflictions, .. Stages],
    };

    /// <summary>Afecção do corpo inteiro operada no membro indicador do NT.</summary>
    private static Func<PatientSnapshot, BodySite, bool> At(BodySite site, Func<PatientSnapshot, bool> present) => (p, s) => s == site && present(p);

    private static bool Never(PatientSnapshot p, BodySite s) => false;
    private static bool Opened(PatientSnapshot p, BodySite s) => Stages.Any(id => p.Get(id, s) > 0);
    private static bool Retracted(PatientSnapshot p, BodySite s) => p.Get(NtIds.RetractedSkin, s) >= Mature;

    private static bool Necrotic(PatientSnapshot p, BodySite s) => s.IsExtremity() && p.Get(NtIds.Gangrene, s) >= NecroticGangrene;
    private static bool ArteryCut(PatientSnapshot p, BodySite s) => p.Get(NtIds.ArterialCut, s) >= Present;

    /// <summary>O reparo arterial é para o corte já seguro pelo torniquete; sem ele, primeiro o torniquete (e um local aberto fecha antes).</summary>
    private static bool ArteryUnderTourniquet(PatientSnapshot p, BodySite s) => ArteryCut(p, s) && p.Get(NtIds.Tourniqueted, s) >= 1;
    private static bool Carotid(PatientSnapshot p) => p.Max(NtIds.CarotidArterialCut) >= Present;
    private static bool Aorta(PatientSnapshot p) => p.Max(NtIds.AorticRupture) >= Present;
    private static bool InternalBleeding(PatientSnapshot p) => p.Max(NtIds.InternalBleeding) >= InternalBleedingIndication;
    private static bool Stroke(PatientSnapshot p) => p.Max(NtIds.Stroke) >= Present;
    private static bool Spinal(PatientSnapshot p) => p.Max(NtIds.SpinalCordInjury) >= Present;
    private static bool NeedsDrain(PatientSnapshot p) =>
        p.Max(NtIds.NeedleCatheter) > NeedleActive && (p.Max(NtIds.Pneumothorax) >= Present || p.Max(NtIds.Tamponade) >= Present);

    /// <summary>Os implantes curam a fratura do membro operado; as do corpo, só no membro indicador (crânio e pescoço na cabeça, costelas no tronco).</summary>
    private static bool Fractured(PatientSnapshot p, BodySite s) => s switch
    {
        BodySite.Head => p.Max(NtIds.FracturedSkull) >= Present || p.Max(NtIds.FracturedNeck) >= Present,
        BodySite.Torso => p.Max(NtIds.FracturedRibs) >= Present,
        _ => p.Get(NtIds.FracturedExtremity, s) >= Present,
    };
}
