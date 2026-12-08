using Barotrauma;

namespace NtcsBotAi;

/// <summary>
/// Física completa para quem arrasta ou faz RCP longe dos jogadores. O jogo liga a física simplificada pela distância ao
/// jogador mais próximo (sem ragdoll: não arrasta nem anima a RCP), com limites nos parâmetros do próprio personagem.
/// Enquanto o atendimento precisa, os limites desse socorrista vão ao infinito; depois voltam ao valor dele.
/// </summary>
internal static class FullPhysics
{
    private static readonly Dictionary<ushort, (Character Character, float Indoors, float Outdoors)> Held = new();

    internal static void Hold(Character character)
    {
        if (Held.ContainsKey(character.ID)) return;
        Held[character.ID] = (character, character.Params.SimplePhysicsDistanceIndoors, character.Params.SimplePhysicsDistanceOutdoors);
        character.Params.SimplePhysicsDistanceIndoors = float.MaxValue;
        character.Params.SimplePhysicsDistanceOutdoors = float.MaxValue;
    }

    internal static void Release(Character character)
    {
        if (!Held.Remove(character.ID, out var original)) return;
        character.Params.SimplePhysicsDistanceIndoors = original.Indoors;
        character.Params.SimplePhysicsDistanceOutdoors = original.Outdoors;
    }

    /// <summary>Rodada nova ou descarregamento: devolve os limites (os IDs se repetem entre rodadas).</summary>
    internal static void ReleaseAll()
    {
        foreach (var (character, indoors, outdoors) in Held.Values)
        {
            if (character.Removed) continue;
            character.Params.SimplePhysicsDistanceIndoors = indoors;
            character.Params.SimplePhysicsDistanceOutdoors = outdoors;
        }
        Held.Clear();
    }
}
