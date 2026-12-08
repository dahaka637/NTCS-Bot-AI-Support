using NtcsBotAi.Core;
using NtcsBotAi.Profiles.Neurotrauma;

namespace NtcsBotAi.Tests;

/// <summary>Perfil do NT, o catálogo dele e (a partir da Task 10) médicos, itens e seleção para os testes.</summary>
public static class Fx
{
    public static readonly NeurotraumaProfile Profile = new();
    public static readonly Catalog Nt = Catalog.From(Profile.Packs);

    /// <summary>Médico com a fórmula do NT conhecida por padrão (checagem do jogo base desligada).</summary>
    public static MedicProfile Medic(float skill = 60, bool isMedic = true, bool simplePhysics = false, bool restricted = false, bool? vanillaSkillCheck = false) =>
        new(MedicId: 1, skill, isMedic, simplePhysics, vanillaSkillCheck, restricted);

    public static ItemOption InHand(string id, int entityId = 100, string[]? tags = null, int? charges = null) =>
        Item(id, ItemSource.InHand, 0, entityId, tags, charges);

    public static ItemOption InWorld(string id, float seconds, int entityId = 200, string[]? tags = null, int? charges = null) =>
        Item(id, ItemSource.World, seconds, entityId, tags, charges);

    /// <summary>Seleção com o catálogo do NT, histórico vazio, instante 0 e sem candidato atual.</summary>
    public static Selection Sel(PatientSnapshot s, MedicProfile m, params ItemOption[] items) =>
        TreatmentSelector.Select(Assessor.Assess(s, Nt.Conditions, null), m, items, new DoseHistory(), 0, null, Nt);

    // Como o plugin fará: grupo do doador e contaminação vêm do perfil.
    private static ItemOption Item(string id, ItemSource source, float seconds, int entityId, string[]? tags, int? charges) =>
        new(id, source, seconds, entityId, Ready: true, tags, charges, Profile.BloodGroupOfItem(id), tags?.Any(Profile.IsContaminationTag) == true);
}
