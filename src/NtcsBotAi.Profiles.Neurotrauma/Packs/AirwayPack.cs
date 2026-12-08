using NtcsBotAi.Core;

namespace NtcsBotAi.Profiles.Neurotrauma;

/// <summary>
/// Via aérea e respiração: parada respiratória, pneumotórax e tamponamento (03 §7–8).
/// As leituras usam o máximo entre locais: o NT pode pôr estas afflictions no corpo ou no torso.
/// </summary>
public sealed class AirwayPack : IProtocolPack
{
    private const string RespiratoryArrestId = "respiratory_arrest";
    private const float CompressionMin = 10;
    private const float NeedleIndication = 5;
    private const float NeedleActive = 20;
    private const float NeedleSeated = 90;
    private const float OrganDamageRise = 8;
    private const float OverdoseMin = 30;
    private const float OxygenLowDrop = 30;

    public string Id => "airway";

    public const string UnsafeUnconsciousId = "unsafe_unconscious";

    /// <summary>Afogando ou sem ar, desacordado: imediato.</summary>
    private const float EndangeredThreat = 0.85f;

    public IReadOnlyList<ConditionDef> Conditions { get; } =
    [
        new(RespiratoryArrestId, Tier.A, [BodySite.Body], [NtIds.RespiratoryArrest], (ctx, _) => ctx.Patient.Max(NtIds.RespiratoryArrest) > 0.1f ? 0.95f : 0),
        new("pneumothorax", Tier.R, [BodySite.Body], [NtIds.Pneumothorax], (ctx, _) => Compression(ctx.Patient.Max(NtIds.Pneumothorax))),
        new("tamponade", Tier.C, [BodySite.Body], [NtIds.Tamponade], (ctx, _) => Compression(ctx.Patient.Max(NtIds.Tamponade))),
        // Desacordado em compartimento perigoso ou de traje sem ar: sem este achado ele nunca entrava no despacho, e o passo de
        // assegurar só roda dentro de um atendimento. Não há intervenção: quem resolve é o passo de assegurar.
        new(UnsafeUnconsciousId, Tier.D, [BodySite.Body], [], (ctx, _) =>
            ctx.Patient.Vitals is { Alive: true, RecentlyIncapacitated: true } v && (v.InUnsafeHull || v.SuitWithoutAir) ? EndangeredThreat : 0),
    ];

    public IReadOnlyList<InterventionDef> Interventions { get; } =
    [
        new()
        {
            // Só XML no NT: sem handler do mod.
            Id = "naloxone", Treats = [RespiratoryArrestId], ItemIds = [NtIds.Naloxone],
            Formula = SkillFormula.VanillaXml, RequiredSkill = 39, Benefit = 0.8f, FailureHarm = 0.6f,
            ApplySeconds = 2, DeliverySeconds = 30, RedoseSeconds = 40, NeedsModProcessing = true,
            RequiredAfflictionIds = [NtIds.OpiateOverdose],
            Blocker = ctx => ctx.Patient.Max(NtIds.OpiateOverdose) <= OverdoseMin ? "sem overdose de opioide" : null,
            Evidence = e => e.After.Max(NtIds.OpiateOverdose) < e.Before.Max(NtIds.OpiateOverdose) ? ExecutionSignal.Triggered : ExecutionSignal.None,
        },
        Bvm("bvm_oxygen", NtIds.OxygenTank, benefit: 0.6f, "sem tanque de oxigênio no ambu"),
        Bvm("bvm_oxygenite", NtIds.OxygeniteTank, benefit: 0.95f, "sem tanque de oxigenita no ambu"),
        new()
        {
            Id = "needle", Treats = ["pneumothorax", "tamponade"], ItemIds = [NtIds.Needle],
            Formula = SkillFormula.Linear, RequiredSkill = 20, Benefit = 0.7f, FailureHarm = 0.3f, ApplySeconds = 2,
            RequiredAfflictionIds = [NtIds.NeedleCatheter, NtIds.OrganDamage, NtIds.Pneumothorax, NtIds.Tamponade], UsesProfileHandler = true,
            TargetSite = _ => BodySite.Torso,
            Blocker = ctx => ctx.Patient.Max(NtIds.Pneumothorax) < NeedleIndication && ctx.Patient.Max(NtIds.Tamponade) < NeedleIndication ? "nunca preventiva"
                : ctx.Patient.Max(NtIds.NeedleCatheter) > NeedleActive ? "agulha ativa" : null,
            Evidence = e => e.After.Max(NtIds.NeedleCatheter) >= NeedleSeated ? ExecutionSignal.Triggered
                : e.After.Max(NtIds.OrganDamage) - e.Before.Max(NtIds.OrganDamage) >= OrganDamageRise ? ExecutionSignal.Failed
                : ExecutionSignal.None,
        },
    ];

    private static float Compression(float strength) => strength >= CompressionMin ? Math.Clamp(strength / 40, 0.3f, 0.9f) : 0;

    // Só XML no NT: sem handler do mod. O tanque precisa estar dentro do ambu.
    private static InterventionDef Bvm(string id, string tank, float benefit, string missingTank) => new()
    {
        Id = id, Treats = [RespiratoryArrestId], ItemIds = [NtIds.Bvm], ReusableItem = true,
        Formula = SkillFormula.None, RequiredSkill = 0, Benefit = benefit, FailureHarm = 0, ApplySeconds = 1, RedoseSeconds = 2,
        RequiredAfflictionIds = [NtIds.OxygenLow, NtIds.RespiratoryArrest],
        RequiredContent = new Dictionary<string, string[]> { [NtIds.Bvm] = [tank] },
        Blocker = ctx => ctx.Item?.Tags?.Contains(tank) == true ? null : missingTank,
        Evidence = e => e.Before.Max(NtIds.OxygenLow) - e.After.Max(NtIds.OxygenLow) >= OxygenLowDrop
            || e.After.Max(NtIds.RespiratoryArrest) < e.Before.Max(NtIds.RespiratoryArrest) ? ExecutionSignal.Triggered : ExecutionSignal.None,
    };
}
