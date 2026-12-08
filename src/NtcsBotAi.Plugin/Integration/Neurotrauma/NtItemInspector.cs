using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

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
        // A bateria avulsa também informa os choques que daria: a do armário quase vazia não esconde a preferência pela adrenalina.
        int? charges = IsShockDevice(id) ? battery is null ? 0 : Shots(battery) : item.HasTag(MobileBattery) ? Shots(item) : null;
        // Pronto: sem recarga do próprio aparelho e sem estar gasto (bateria zerada, tanque no fim). A bateria gasta dentro do aparelho
        // aparece como carga 0, para a seleção planejar a troca.
        var ready = !ItemFinder.Depleted(item);
        return new ItemOption(id, source, secondsToHand, item.ID, ready, tags, charges,
            profile?.BloodGroupOfItem(id), Contaminated: profile is not null && tags.Any(profile.IsContaminationTag));
    }

    public float? Charge(Item item) => Battery(item)?.Condition;

    private static bool IsShockDevice(string id) => id is "aed" or "defibrillator";

    private static readonly Identifier MobileBattery = "mobilebattery".ToIdentifier();

    /// <summary>Choques que a bateria dá: cada um gasta 10 (fulgúrio) ou 20 de condição, e o NT aceita a última carga parcial.</summary>
    private static int Shots(Item battery) => (int)Math.Ceiling(battery.Condition / (battery.Prefab.Identifier.Value.Contains("fulgurium") ? 10f : 20f));

    private static Item? Battery(Item item) => item.ContainedItems.FirstOrDefault(i => i.Prefab.Identifier.Value.Contains("battery"));
}
