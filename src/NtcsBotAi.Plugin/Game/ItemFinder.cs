using Barotrauma;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>Procura itens de tratamento para o médico e decide se é seguro pegá-los (FR-04: nunca de outro personagem vivo).</summary>
internal static class ItemFinder
{
    private const float InventorySeconds = 1;

    /// <summary>Tempo até a mão de um item no mundo: distância ÷ 300 + 1 s (03 §4).</summary>
    private const float WorldUnitsPerSecond = 300;

    private static readonly InvSlotType[] Hands = [InvSlotType.RightHand, InvSlotType.LeftHand];
    private static readonly InvSlotType[] AnySlot = [InvSlotType.Any];

    /// <summary>Opções na mão, no inventário (inclusive mochilas) e no mundo do mesmo submarino.</summary>
    internal static IReadOnlyList<ItemOption> Options(Character medic, IReadOnlySet<string> itemIds, RoundCoordinator round, AssignmentKey key, double now)
    {
        var options = new List<ItemOption>();
        var seen = new HashSet<ushort>();
        foreach (var item in medic.HeldItems) Add(item, ItemSource.InHand, 0);
        foreach (var item in medic.Inventory.AllItems)
        {
            Add(item, ItemSource.Inventory, InventorySeconds);
            foreach (var inner in item.ContainedItems) Add(inner, ItemSource.Inventory, InventorySeconds);
        }
        foreach (var item in Item.ItemList)
        {
            if (!itemIds.Contains(item.Prefab.Identifier.Value) || !SameSub(medic, item)) continue;
            if (round.Failures.Has(FailureMemory.UnreachableItem(medic.ID, item.ID), now) || !IsSafeToTake(medic, item, round, key, now, requireReach: false)) continue;
            Add(item, ItemSource.World, Vector2.Distance(medic.WorldPosition, WhereIs(item)) / WorldUnitsPerSecond + 1);
        }
        return options;

        void Add(Item item, ItemSource source, float seconds)
        {
            // A memória de falhas vale também para o que o médico carrega: o refil que o jogo recusou não volta em laço.
            if (item.Removed || !itemIds.Contains(item.Prefab.Identifier.Value) || InBreathingGear(item)
                || round.Failures.Has(FailureMemory.UnreachableItem(medic.ID, item.ID), now) || !seen.Add(item.ID)) return;
            if (Runtime.Inspector is { } inspector) options.Add(inspector.Describe(item, source, seconds));
        }
    }

    /// <summary>
    /// Nunca de outro personagem vivo, jogador ou bot, mesmo desmaiado (nem em contêiner aninhado); do corpo de um morto, sim
    /// (ADR-0019: o que ele carregava salva outro, e o jogo deixa abrir o inventário de quem caiu). Nunca de um traje ou máscara. Com condição, sem reserva de
    /// outra dupla e, se pedido, ao alcance do médico. Chamada antes da busca e de novo imediatamente antes de pegar.
    /// </summary>
    internal static bool IsSafeToTake(Character medic, Item item, RoundCoordinator round, AssignmentKey key, double now, bool requireReach) =>
        !item.Removed && item.Condition > 0 && !InBreathingGear(item)
        && (item.GetRootInventoryOwner() is not Character owner || owner == medic || owner.IsDead)
        && !round.Reservations.IsReservedByOther(item.ID, key, now) && !InsideReservedByOther(item, round, key, now)
        && (!requireReach || CanReach(medic, item));

    /// <summary>Dentro de um item reservado por outra dupla (a bateria do AED que outro médico foi buscar).</summary>
    private static bool InsideReservedByOther(Item item, RoundCoordinator round, AssignmentKey key, double now)
    {
        for (var parent = item.ParentInventory?.Owner as Item; parent is not null; parent = parent.ParentInventory?.Owner as Item)
            if (round.Reservations.IsReservedByOther(parent.ID, key, now)) return true;
        return false;
    }

    /// <summary>Abaixo disto o tanque não serve para carregar o Ambu (o mesmo corte do tanque do traje).</summary>
    private const float MinTankPercent = 10;

    /// <summary>
    /// Nunca o tanque de um traje ou máscara (nem o do próprio médico, que ficaria sem ar), nem um tanque quase vazio: o Ambu
    /// carregado com ele não ventilaria.
    /// </summary>
    internal static bool InBreathingGear(Item item) =>
        item.ParentInventory?.Owner is Item parent && parent.HasTag(Tags.DivingGear) || item.HasTag(Tags.OxygenSource) && Depleted(item);

    /// <summary>Conteúdo que não serve mais: sem condição (bateria zerada, antisséptico no fim) ou tanque abaixo de 10%.</summary>
    internal static bool Depleted(Item item) => item.Condition <= 0 || item.HasTag(Tags.OxygenSource) && item.ConditionPercentage < MinTankPercent;

    /// <summary>
    /// Onde buscar o item: guardado no inventário de alguém (o corpo de quem morreu), a posição dele não acompanha o portador e fica
    /// onde o item foi pego; vale a do portador.
    /// </summary>
    internal static Vector2 WhereIs(Item item) => Holder(item)?.WorldPosition ?? item.WorldPosition;

    /// <summary>A distância de onde o médico pega algo do corpo de um morto.</summary>
    private const float CorpseReach = 150;

    /// <summary>
    /// Ao alcance para pegar. No corpo de um morto, o alcance é a distância e o inventário acessível (o jogo deixa abrir o de quem
    /// morreu): a checagem do jogo exige interagir com o personagem, o que um corpo nunca permite a um bot (smoke saque, sonda), e
    /// nada era pego. O resto, a do jogo.
    /// </summary>
    internal static bool CanReach(Character medic, Item item) =>
        Holder(item) is { IsDead: true } corpse
            ? Vector2.Distance(medic.WorldPosition, corpse.WorldPosition) <= CorpseReach && corpse.IsInventoryAccessibleTo(medic) && !corpse.Inventory.Locked
            : medic.CanInteractWith(item);

    /// <summary>O personagem em cujo inventário (mesmo aninhado) o item está, ou <c>null</c>.</summary>
    internal static Character? Holder(Item item) => item.GetRootInventoryOwner() as Character;

    /// <summary>Põe o item com o médico: nas mãos se possível, senão num espaço livre.</summary>
    internal static bool TakeItem(Character medic, Item item) => medic.Inventory.TryPutItem(item, medic, Hands) || StoreItem(medic, item);

    /// <summary>
    /// Guarda o item num espaço livre do inventário (não nas mãos). O jogo recusa a inserção sem a lista de espaços permitidos:
    /// sem ela, a tentativa sempre falhava.
    /// </summary>
    internal static bool StoreItem(Character medic, Item item) => medic.Inventory.TryPutItem(item, medic, AnySlot);

    internal static Item? Resolve(int entityId) => Entity.FindEntityByID((ushort)entityId) as Item;

    /// <summary>O item está com o médico (mão ou inventário).</summary>
    internal static bool IsWithMedic(Character medic, Item item) => !item.Removed && item.GetRootInventoryOwner() == medic;

    private static bool SameSub(Character medic, Item item) =>
        item.Submarine is { } sub && (medic.Submarine is null || sub == medic.Submarine || medic.Submarine.IsConnectedTo(sub));
}
