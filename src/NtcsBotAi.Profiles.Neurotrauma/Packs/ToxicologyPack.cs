using NtcsBotAi.Core;

namespace NtcsBotAi.Profiles.Neurotrauma;

/// <summary>
/// Toxicologia (03 §7–8, auditoria de aflições): infecção husk, venenos, radiação e sepse. Itens do jogo base (calyxanida,
/// antídotos, antirad) e o antibiótico sistêmico do NT; sem este pacote, nenhum bot tratava essas aflições (a IA do jogo base não
/// age sob o NT). Requisitos de skill do XML de cada item.
/// </summary>
public sealed class ToxicologyPack : IProtocolPack
{
    public string Id => "toxicology";

    public IReadOnlyList<ConditionDef> Conditions { get; } =
    [
        // Até 100 o husk vence e o paciente vira um; a calyxanida cura de vez.
        new("husk_infection", Tier.C, [BodySite.Body], [NtIds.HuskInfection], (ctx, _) => ctx.Patient.Body(NtIds.HuskInfection) switch
        {
            >= 80 => 0.85f,
            >= 50 => 0.6f,
            >= 5 => 0.3f,
            _ => 0,
        }),
        // O NT faz cianeto, sufforina e morbusina pararem a respiração e o coração.
        Poison("cyanide_poisoning", NtIds.CyanidePoisoning, lethal: true),
        Poison("sufforin_poisoning", NtIds.SufforinPoisoning, lethal: true),
        Poison("morbusine_poisoning", NtIds.MorbusinePoisoning, lethal: true),
        Poison("deliriumine_poisoning", NtIds.DeliriuminePoisoning, lethal: false),
        new("radiation_sickness", Tier.O, [BodySite.Body], [NtIds.RadiationSickness], (ctx, _) => ctx.Patient.Body(NtIds.RadiationSickness) switch
        {
            >= 100 => 0.6f,
            >= 25 => 0.3f,
            _ => 0,
        }),
        // Cresce sozinha (+0,05/s) e leva a gangrena, dano neurológico e de órgãos.
        new("sepsis", Tier.C, [BodySite.Body], [NtIds.Sepsis], (ctx, _) => ctx.Patient.Body(NtIds.Sepsis) switch
        {
            >= 40 => 0.6f,
            >= 10 => 0.4f,
            _ => 0,
        }),
    ];

    public IReadOnlyList<InterventionDef> Interventions { get; } =
    [
        // Sucesso: husk −100; falha: −60. Num paciente sem husk ela lesa órgãos: a condição só existe com a infecção.
        Cure("calyxanide", "husk_infection", NtIds.Calyxanide, NtIds.HuskInfection, requiredSkill: 22, failureHarm: 0.1f, redose: 30),
        // Sucesso e falha reduzem o veneno igual: sem dano da falha.
        Cure("cyanide_antidote", "cyanide_poisoning", NtIds.CyanideAntidote, NtIds.CyanidePoisoning, requiredSkill: 26, failureHarm: 0, redose: 15),
        Cure("sufforin_antidote", "sufforin_poisoning", NtIds.SufforinAntidote, NtIds.SufforinPoisoning, requiredSkill: 24, failureHarm: 0, redose: 15),
        Cure("morbusine_antidote", "morbusine_poisoning", NtIds.MorbusineAntidote, NtIds.MorbusinePoisoning, requiredSkill: 20, failureHarm: 0, redose: 15),
        Cure("deliriumine_antidote", "deliriumine_poisoning", NtIds.DeliriumineAntidote, NtIds.DeliriuminePoisoning, requiredSkill: 25, failureHarm: 0, redose: 15),
        // Sucesso: radiação −100; falha: −25.
        Cure("antirad", "radiation_sickness", NtIds.AntiRad, NtIds.RadiationSickness, requiredSkill: 35, failureHarm: 0.05f, redose: 30),
        new()
        {
            // Só XML no NT: afantibiotics +5/s por 10 s (+3 na falha); com ele presente, a sepse cai 1/s, mas rim e fígado sofrem
            // (+0,175/s): uma dose de cada vez, nunca com a anterior agindo.
            Id = "antibiotics", Treats = ["sepsis"], ItemIds = [NtIds.Antibiotics],
            Formula = SkillFormula.VanillaXml, RequiredSkill = 25, Benefit = 0.8f, FailureHarm = 0,
            ApplySeconds = 2, DeliverySeconds = 10, RedoseSeconds = 60, NeedsModProcessing = true,
            RequiredAfflictionIds = [NtIds.Sepsis, NtIds.AfAntibiotics],
            Blocker = ctx => ctx.Patient.Body(NtIds.AfAntibiotics) > 10 ? "antibiótico ainda agindo" : null,
            Evidence = e => e.After.Body(NtIds.AfAntibiotics) > e.Before.Body(NtIds.AfAntibiotics) ? ExecutionSignal.Triggered : ExecutionSignal.None,
        },
    ];

    private static ConditionDef Poison(string id, string affliction, bool lethal) =>
        new(id, Tier.C, [BodySite.Body], [affliction], (ctx, _) => ctx.Patient.Body(affliction) switch
        {
            >= 50 => lethal ? 0.9f : 0.6f,
            >= 5 => lethal ? 0.6f : 0.4f,
            _ => 0,
        });

    // Só XML: o item reduz a aflição direto, sem handler do mod.
    private static InterventionDef Cure(string id, string treats, string item, string affliction, float requiredSkill, float failureHarm, float redose) => new()
    {
        Id = id, Treats = [treats], ItemIds = [item],
        Formula = SkillFormula.VanillaXml, RequiredSkill = requiredSkill, Benefit = 0.9f, FailureHarm = failureHarm, ApplySeconds = 2, RedoseSeconds = redose,
        RequiredAfflictionIds = [affliction],
        Evidence = e => e.After.Body(affliction) < e.Before.Body(affliction) ? ExecutionSignal.Triggered : ExecutionSignal.None,
    };
}
