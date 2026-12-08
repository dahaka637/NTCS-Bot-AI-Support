using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Itens do Neurotrauma: conteúdo utilizável e tags como <c>Tags</c> (o conteúdo gasto conta como ausente, e a seleção planeja a
/// troca), grupo sanguíneo e contaminação pelo perfil, carga do AED.
/// </summary>
internal sealed class NtItemInspector : IItemInspector
{
    public ItemOption Describe(Item item, ItemSource source, float secondsToHand)
    {
        var id = item.Prefab.Identifier.Value;
        var tags = item.ContainedItems.Where(i => !ItemFinder.Depleted(i)).Select(i => i.Prefab.Identifier.Value).Concat(item.GetTags().Select(t => t.Value)).ToArray();
        var profile = Runtime.Profile;
        var battery = Battery(item);
        // AED e desfibrilador: prontos só com bateria; cada choque gasta 10 (fulgúrio) ou 20 de condição, e a última carga pode ser parcial.
        int? charges = IsShockDevice(id) ? battery is null ? 0 : (int)Math.Ceiling(battery.Condition / (battery.Prefab.Identifier.Value.Contains("fulgurium") ? 10f : 20f)) : null;
        // Pronto é só a recarga do próprio aparelho; a bateria gasta aparece como carga 0, para a seleção planejar a troca.
        var ready = item.Condition > 0;
        return new ItemOption(id, source, secondsToHand, item.ID, ready, tags, charges,
            profile?.BloodGroupOfItem(id), Contaminated: profile is not null && tags.Any(profile.IsContaminationTag));
    }

    public float? Charge(Item item) => Battery(item)?.Condition;

    private static bool IsShockDevice(string id) => id is "aed" or "defibrillator";

    private static Item? Battery(Item item) => item.ContainedItems.FirstOrDefault(i => i.Prefab.Identifier.Value.Contains("battery"));
}
