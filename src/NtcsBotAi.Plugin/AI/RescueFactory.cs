using Barotrauma;
using Barotrauma.Plugins;

namespace NtcsBotAi;

/// <summary>
/// Entrada da IA (ADR-0002): a ordem <c>rescue</c>, dada ou autônoma, vira o objetivo de resgate do NtcsBotAi.
/// Fora das condições devolve <c>null</c>, e o jogo segue com o objetivo dele.
/// </summary>
internal sealed class RescueFactory : IOrderObjectiveFactory
{
    private static readonly Identifier Rescue = "rescue".ToIdentifier();

    // O jogo consulta as factories antes do próprio switch: uma exceção aqui subiria para a IA dele.
    public AIObjective? CreateObjectiveFromOrder(AIObjectiveManager objectiveManager, Order order, Character character, float priorityModifier) =>
        Guard.Run<AIObjective?>("factory", () => Create(objectiveManager, order, character, priorityModifier), null);

    private static AIObjective? Create(AIObjectiveManager objectiveManager, Order order, Character character, float priorityModifier)
    {
        // Só a composição decide (Enabled), não a configuração: o objetivo fica no bot e obedece ao liga/desliga na hora.
        if (order.Identifier != Rescue || !character.IsHuman || !Runtime.Enabled || Runtime.IsMultiplayerClient) return null;
        Runtime.FactoryHits++;
        Runtime.InjectedBots.Add(character.Name);
        return new MedicRescueAllObjective(character, objectiveManager, priorityModifier);
    }
}
