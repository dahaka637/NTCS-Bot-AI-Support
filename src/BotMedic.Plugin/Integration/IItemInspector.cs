using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>Descreve um item do jogo para a seleção, com o que o perfil sabe dele (conteúdo, prontidão, sangue).</summary>
internal interface IItemInspector
{
    ItemOption Describe(Item item, ItemSource source, float secondsToHand);
}
