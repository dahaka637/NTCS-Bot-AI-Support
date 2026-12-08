using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Lê do jogo a situação do bot que decide o mandato (02 §6.3).</summary>
internal static class DutyReader
{
    private static readonly Identifier RescueOrder = "rescue".ToIdentifier();
    private static readonly Identifier WaitOrder = "wait".ToIdentifier();
    private static readonly Identifier MedicalSkill = "medical".ToIdentifier();

    internal static bool IsMedicByJob(Character character) =>
        character.Info?.Job?.Prefab.Identifier.Value.Contains("medicaldoctor", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Médico pela profissão ou substituto escolhido pelo coordenador.</summary>
    internal static bool IsMedic(Character character) => IsMedicByJob(character) || Runtime.Round?.IsActingMedic(character.ID) == true;

    internal static DutyState Read(Character character, AIObjectiveManager manager) => new(
        IsMedic(character),
        HasRescueOrder: manager.CurrentOrders.Any(o => o.Identifier == RescueOrder),
        HasWaitOrder: manager.CurrentOrders.Any(o => o.Identifier == WaitOrder),
        InCombat: manager.HasActiveObjective<AIObjectiveCombat>(),
        InDanger: manager.GetObjective<AIObjectiveFindSafety>()?.Priority >= 100,
        // Com a fisiologia do mod: o paciente em parada não se trata sozinho só porque "acordou" por um instante.
        Conscious: !(Runtime.Round?.RecentlyIncapacitated(character, RoundCoordinator.Now) ?? character.IsUnconscious),
        OutsideSub: character.CurrentHull is null,
        HasDivingProtection: HasDivingProtection(character));

    /// <summary>Bot com a ordem Aguardar: intocável para os outros bots (desenho da cirurgia §7.3).</summary>
    internal static bool HasWaitOrder(Character character) =>
        character.AIController is HumanAIController ai && ai.ObjectiveManager.CurrentOrders.Any(o => o.Identifier == WaitOrder);

    internal static Mandate Mandate(Character character, AIObjectiveManager manager) => MandatePolicy.For(Read(character, manager), Runtime.Options);

    internal static float MedicalSkillOf(Character character) => character.GetSkillLevel(MedicalSkill);

    /// <summary>O socorrista como a seleção o vê (Task 11, Passo 1). Não-médico socorrendo outro só trata ameaça à vida.</summary>
    internal static MedicProfile MedicProfileOf(Character character, Character patient, AIObjectiveManager manager) => new(
        // SimplePhysics falso: o RCP liga a física completa do socorrista (FullPhysics), então não é mais um bloqueio.
        character.ID, character.GetSkillLevel(MedicalSkill), IsMedic(character), SimplePhysics: false,
        Runtime.Probe?.VanillaSkillCheck, Restricted: Runtime.Probe?.ProcessingKnown != true,
        // Paciente com a ordem Aguardar só é atendido na emergência (ADR-0020): só o que ameaça a vida.
        LifeSavingOnly: patient != character && (Mandate(character, manager) == NtcsBotAi.Core.Mandate.LifeSavingOnly || HasWaitOrder(patient)));

    /// <summary>Traje de mergulho com oxigênio e sem falta de ar.</summary>
    internal static bool HasDivingProtection(Character character) => HumanAIController.HasDivingSuit(character) && !character.IsLowInOxygen;
}
