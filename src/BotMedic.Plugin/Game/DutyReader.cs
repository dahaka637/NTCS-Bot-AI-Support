using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>Lê do jogo a situação do bot que decide o mandato (02 §6.3).</summary>
internal static class DutyReader
{
    private static readonly Identifier RescueOrder = "rescue".ToIdentifier();
    private static readonly Identifier WaitOrder = "wait".ToIdentifier();

    internal static bool IsMedic(Character character) =>
        character.Info?.Job?.Prefab.Identifier.Value.Contains("medicaldoctor", StringComparison.OrdinalIgnoreCase) == true;

    internal static DutyState Read(Character character, AIObjectiveManager manager) => new(
        IsMedic(character),
        HasRescueOrder: manager.CurrentOrders.Any(o => o.Identifier == RescueOrder),
        HasWaitOrder: manager.CurrentOrders.Any(o => o.Identifier == WaitOrder),
        InCombat: manager.HasActiveObjective<AIObjectiveCombat>(),
        InDanger: manager.GetObjective<AIObjectiveFindSafety>()?.Priority >= 100,
        Conscious: !character.IsUnconscious,
        OutsideSub: character.CurrentHull is null,
        HasDivingProtection: HasDivingProtection(character));

    internal static Mandate Mandate(Character character, AIObjectiveManager manager) => MandatePolicy.For(Read(character, manager), Runtime.Options);

    /// <summary>Traje de mergulho com oxigênio e sem falta de ar.</summary>
    internal static bool HasDivingProtection(Character character) => HumanAIController.HasDivingSuit(character) && !character.IsLowInOxygen;
}
