using Barotrauma;

namespace BotMedic;

/// <summary>
/// Objetivo de resgate do BotMedic. Por enquanto só repassa ao objetivo do jogo (pass-through da Task 1):
/// prova a injeção sem mudar o comportamento.
/// </summary>
internal sealed class MedicRescueAllObjective(Character character, AIObjectiveManager objectiveManager, float priorityModifier)
    : AIObjectiveRescueAll(character, objectiveManager, priorityModifier)
{
}
