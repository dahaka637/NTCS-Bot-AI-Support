using Barotrauma;

namespace NtcsBotAi;

internal enum FetchResult { Walking, Taken, Reserved, Unreachable, Unsafe }

/// <summary>
/// Busca um item do mundo para o médico: reserva, caminha até ele e, imediatamente antes de pegar, confere de novo que é seguro
/// (FR-04: o GetItem do jogo pegaria sem essa checagem). Usada pela escolha de tratamento e pelo preparo da cirurgia.
/// </summary>
internal static class ItemFetch
{
    private const float ItemReach = 50;

    /// <param name="shelf">De onde o item saiu (para levar junto outros do mesmo armário).</param>
    internal static FetchResult Fetch(StepContext ctx, Item item, out Inventory? shelf)
    {
        shelf = null;
        var (round, key) = (ctx.Round, ctx.Session.Key);
        if (!round.Reservations.TryReserve(item.ID, key, ctx.Now) || !ItemFinder.IsSafeToTake(ctx.Medic, item, round, key, ctx.Now, requireReach: false))
            return FetchResult.Reserved;
        round.Ownership.ReportProgress(key, $"acquire:{item.ID}", ctx.Now);
        // Ao alcance (o corpo ao lado do paciente, o armário à frente), pega sem esperar a caminhada terminar: o "ir até" do jogo não
        // termina diante de um corpo (exige interagir com o personagem) nem de um item guardado (a posição dele fica onde foi pego).
        if (!ItemFinder.CanReach(ctx.Medic, item))
        {
            // Guardado no inventário de alguém (o corpo de quem morreu), o alvo é o portador.
            ISpatialEntity target = ItemFinder.Holder(item) is { } holder ? holder : item;
            var walk = ctx.RunChild($"goto-item:{item.ID}", () =>
                new AIObjectiveGoTo(target, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier) { CloseEnough = ItemReach });
            if (walk == ChildState.Running) return FetchResult.Walking;
            if (walk == ChildState.Failed) return FetchResult.Unreachable;
        }
        ctx.CancelChildren();

        // O item pode ter mudado de dono durante a caminhada: confere de novo, já ao alcance, antes de pegar.
        shelf = item.ParentInventory;
        if (!ItemFinder.IsSafeToTake(ctx.Medic, item, round, key, ctx.Now, requireReach: true) || !ItemFinder.TakeItem(ctx.Medic, item))
            return FetchResult.Unsafe;
        round.Ownership.ReportProgress(key, $"pickup:{item.ID}", ctx.Now);
        return FetchResult.Taken;
    }
}
