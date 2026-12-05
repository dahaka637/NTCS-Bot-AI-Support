using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>Itens do Neurotrauma: conteúdo e tags como <c>Tags</c>, grupo sanguíneo e contaminação pelo perfil. Carga do AED na Task 13.</summary>
internal sealed class NtItemInspector : IItemInspector
{
    public ItemOption Describe(Item item, ItemSource source, float secondsToHand)
    {
        var id = item.Prefab.Identifier.Value;
        var tags = item.ContainedItems.Select(i => i.Prefab.Identifier.Value).Concat(item.GetTags().Select(t => t.Value)).ToArray();
        var profile = Runtime.Profile;
        return new ItemOption(id, source, secondsToHand, item.ID, Ready: item.Condition > 0, tags, Charges: null,
            profile?.BloodGroupOfItem(id), Contaminated: profile is not null && tags.Any(profile.IsContaminationTag));
    }
}
