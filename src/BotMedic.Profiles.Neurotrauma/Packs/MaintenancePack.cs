using BotMedic.Core;

namespace BotMedic.Profiles.Neurotrauma;

/// <summary>
/// Manutenção e escalonamento (03 §7–8, §10): trocar bandagem suja, tirar o torniquete depois do reparo, tratar ferida
/// infectada e avisar quando o paciente precisa de cirurgia (achado do grupo X, só informativo).
/// </summary>
public sealed class MaintenancePack : IProtocolPack
{
    /// <summary>Ameaça mínima, só para o achado existir: o peso do grupo X é 0 e 0 significaria "ausente".</summary>
    private const float InformativeThreat = 0.01f;

    private static readonly BodySite[] Extremities = [BodySite.LeftArm, BodySite.RightArm, BodySite.LeftLeg, BodySite.RightLeg];
    private static readonly BodySite[] Limbs = [BodySite.Head, BodySite.Torso, .. Extremities];

    public string Id => "maintenance";

    public IReadOnlyList<ConditionDef> Conditions { get; } =
    [
        new("dirty_bandage", Tier.K, Limbs, [NtIds.BandagedDirty, NtIds.Bleeding], (ctx, site) =>
            ctx.Patient.Get(NtIds.BandagedDirty, site) >= 10 && ctx.Patient.Get(NtIds.Bleeding, site) <= 5 ? 0.2f : 0),
        new("tourniquet_after_repair", Tier.K, Extremities, [NtIds.Tourniqueted, NtIds.ArterialCut], (ctx, site) =>
            ctx.Patient.Get(NtIds.Tourniqueted, site) >= 1 && ctx.Patient.Get(NtIds.ArterialCut, site) <= 0 ? 0.4f : 0),
        new("infected_wound", Tier.K, Limbs, [NtIds.InfectedWound], (ctx, site) => ctx.Patient.Get(NtIds.InfectedWound, site) >= 20 ? 0.2f : 0),
        new("needs_surgery", Tier.X, [BodySite.Body],
            [NtIds.ArterialCut, NtIds.Tourniqueted, NtIds.AorticRupture, NtIds.CarotidArterialCut, NtIds.InternalBleeding, NtIds.Pneumothorax, NtIds.NeedleCatheter, NtIds.Gangrene],
            (ctx, _) => NeedsSurgery(ctx.Patient) ? InformativeThreat : 0),
    ];

    public IReadOnlyList<InterventionDef> Interventions { get; } =
    [
        new()
        {
            // A bandagem nova remove a suja.
            Id = "rebandage", Treats = ["dirty_bandage"], ItemIds = [NtIds.AntiBleeding1, NtIds.AntiBleeding2],
            Formula = SkillFormula.Linear, RequiredSkill = 10, Benefit = 0.8f, FailureHarm = 0.05f, ApplySeconds = 2, RedoseSeconds = 6,
            RequiredAfflictionIds = [NtIds.BandagedDirty], UsesProfileHandler = true,
            Evidence = e => e.After.Get(NtIds.BandagedDirty, e.Site) < e.Before.Get(NtIds.BandagedDirty, e.Site) ? ExecutionSignal.Triggered : ExecutionSignal.None,
        },
        new()
        {
            // A tesoura tira o torniquete e as bandagens do membro; se o sangramento voltar, limb_bleeding reaparece.
            Id = "remove_tourniquet", Treats = ["tourniquet_after_repair"], ItemIds = [NtIds.TraumaShears], ReusableItem = true,
            Formula = SkillFormula.Linear, RequiredSkill = 10, Benefit = 0.9f, FailureHarm = 0.1f, ApplySeconds = 2,
            RequiredAfflictionIds = [NtIds.Tourniqueted, NtIds.PlasterCast, NtIds.Bleeding], UsesProfileHandler = true,
            Blocker = ctx => ctx.Patient.Get(NtIds.PlasterCast, ctx.Site) > 0 ? "a tesoura removeria o gesso" : null,
            Evidence = e => e.Before.Get(NtIds.Tourniqueted, e.Site) >= 1 && e.After.Get(NtIds.Tourniqueted, e.Site) <= 0 ? ExecutionSignal.Triggered
                : e.After.Get(NtIds.Bleeding, e.Site) - e.Before.Get(NtIds.Bleeding, e.Site) >= 10 ? ExecutionSignal.Failed
                : ExecutionSignal.None,
        },
        new()
        {
            Id = "ointment_infection", Treats = ["infected_wound"], ItemIds = [NtIds.Ointment, NtIds.AntisepticSpray],
            Formula = SkillFormula.Linear, RequiredSkill = 10, Benefit = 0.7f, FailureHarm = 0, ApplySeconds = 2, RedoseSeconds = 10,
            RequiredAfflictionIds = [NtIds.Ointmented],
            RequiredContent = new Dictionary<string, string> { [NtIds.AntisepticSpray] = NtIds.Antiseptic },
            UsesProfileHandler = true,
            Blocker = ctx => ctx.Item?.ItemId == NtIds.AntisepticSpray && ctx.Item.Tags?.Contains(NtIds.Antiseptic) != true ? "spray sem antisséptico" : null,
            Evidence = e => e.After.Get(NtIds.Ointmented, e.Site) > e.Before.Get(NtIds.Ointmented, e.Site) ? ExecutionSignal.Triggered : ExecutionSignal.None,
        },
    ];

    /// <summary>Gatilhos de 03 §10.</summary>
    private static bool NeedsSurgery(PatientSnapshot p) =>
        Extremities.Any(s => p.Get(NtIds.ArterialCut, s) > 0 && p.Get(NtIds.Tourniqueted, s) >= 1)
        || p.Max(NtIds.AorticRupture) > 0.1f
        || p.Max(NtIds.CarotidArterialCut) > 0.1f
        || p.Max(NtIds.InternalBleeding) >= 20
        || p.Max(NtIds.Pneumothorax) > 0.1f && p.Max(NtIds.NeedleCatheter) > 20
        || p.Max(NtIds.Gangrene) >= 15;
}
