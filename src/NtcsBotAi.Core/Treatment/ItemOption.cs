namespace NtcsBotAi.Core;

public enum ItemSource { InHand, Inventory, World }

/// <summary>
/// Um item que o médico pode usar. <c>Ready</c> é falso sem bateria, conteúdo ou condição; <c>Tags</c> traz os itens
/// contidos e as tags do item; <c>Charges</c> é nulo quando desconhecido (tratado como suficiente).
/// </summary>
public sealed record ItemOption(string ItemId, ItemSource Source, float SecondsToHand, int? ItemEntityId, bool Ready = true,
    string[]? Tags = null, int? Charges = null, BloodGroup? DonorGroup = null, bool Contaminated = false);
