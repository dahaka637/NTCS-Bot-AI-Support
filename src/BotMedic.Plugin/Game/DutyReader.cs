using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Lê do jogo a situação que decide o mandato. Parcial na Task 6 (profissão e ordem);
/// a Task 7 acrescenta combate, perigo, ordem <c>wait</c> e proteção fora do sub.
/// </summary>
internal static class DutyReader
{
    private static readonly Identifier MedicalDoctor = "medicaldoctor".ToIdentifier();
    private static readonly BotMedicOptions Options = new();

    internal static bool IsMedic(Character character) => character.Info?.Job?.Prefab.Identifier == MedicalDoctor;

    internal static Mandate Mandate(Character character, bool hasRescueOrder) => MandatePolicy.For(
        new DutyState(IsMedic(character), hasRescueOrder, HasWaitOrder: false, InCombat: false, InDanger: false,
            Conscious: !character.IsUnconscious, OutsideSub: character.Submarine is null, HasDivingProtection: false),
        Options);
}
