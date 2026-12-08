using Barotrauma;

namespace NtcsBotAi;

/// <summary>Tira da IA dos bots os objetivos criados pelo NtcsBotAi, para o plugin descarregar limpo (NFR-09).</summary>
internal static class Unloader
{
    internal static void RemoveOurObjectives()
    {
        foreach (var character in Character.CharacterList.ToArray())
            if (character.AIController is HumanAIController ai)
                Guard.Run("descarregar", () => Remove(ai.ObjectiveManager));
    }

    private static bool Ours(AIObjective? objective) => objective?.GetType().Assembly == typeof(Unloader).Assembly;

    private static void Remove(AIObjectiveManager manager)
    {
        var removed = manager.Objectives.RemoveAll(Ours) > 0;
        removed |= manager.CurrentOrders.RemoveAll(order => Ours(order.Objective)) > 0;
        foreach (var (objective, handle) in manager.DelayedObjectives.ToArray())
        {
            if (!Ours(objective)) continue;
            CoroutineManager.StopCoroutines(handle);
            manager.DelayedObjectives.Remove(objective);
            removed = true;
        }

        // Recalcular CurrentOrder e CurrentObjective, que ainda podem apontar para objetivos nossos.
        if (Ours(manager.ForcedOrder)) manager.ClearForcedOrder();
        else if (removed) manager.SortObjectives();
    }
}
