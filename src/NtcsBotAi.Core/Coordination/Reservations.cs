namespace NtcsBotAi.Core;

/// <summary>Reserva exclusiva de itens por dupla médico × paciente, com validade (FR-03).</summary>
public sealed class Reservations
{
    /// <summary>Reserva sem renovação vence depois disto.</summary>
    public const double TtlSeconds = 60;

    private readonly Dictionary<int, (AssignmentKey Owner, double At)> byItem = new();

    /// <summary>Reserva (ou renova) o item; falha se outra dupla tiver uma reserva válida.</summary>
    public bool TryReserve(int itemId, AssignmentKey owner, double now)
    {
        if (IsReservedByOther(itemId, owner, now)) return false;
        byItem[itemId] = (owner, now);
        return true;
    }

    public bool IsReservedByOther(int itemId, AssignmentKey owner, double now) =>
        Valid(itemId, now) is { } reservation && reservation.Owner != owner;

    public void Release(int itemId, AssignmentKey owner)
    {
        if (byItem.TryGetValue(itemId, out var reservation) && reservation.Owner == owner) byItem.Remove(itemId);
    }

    public void ReleaseAll(AssignmentKey owner)
    {
        foreach (var itemId in byItem.Where(kv => kv.Value.Owner == owner).Select(kv => kv.Key).ToList()) byItem.Remove(itemId);
    }

    /// <summary>Id do médico que reservou o item, ou <c>null</c> se livre ou vencido.</summary>
    public int? ReservedBy(int itemId, double now) => Valid(itemId, now)?.Owner.MedicId;

    private (AssignmentKey Owner, double At)? Valid(int itemId, double now) =>
        byItem.TryGetValue(itemId, out var reservation) && now - reservation.At <= TtlSeconds ? reservation : null;
}
