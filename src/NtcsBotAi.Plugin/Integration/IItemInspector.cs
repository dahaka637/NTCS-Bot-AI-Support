using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Descreve um item do jogo para a seleção, com o que o perfil sabe dele (conteúdo, prontidão, sangue).</summary>
internal interface IItemInspector
{
    ItemOption Describe(Item item, ItemSource source, float secondsToHand);

    /// <summary>Carga do aparelho (condição da bateria), ou <c>null</c> se o item não tiver bateria.</summary>
    float? Charge(Item item);
}
