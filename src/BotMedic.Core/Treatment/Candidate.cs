namespace BotMedic.Core;

/// <summary>
/// Uma opção viável: intervenção, achado, local e item. <c>EtrSeconds</c> é o tempo esperado até o efeito
/// (o ETR da intervenção, se ela tiver; senão tempo até a mão + aplicação).
/// </summary>
public sealed record Candidate(InterventionDef Intervention, Finding Finding, BodySite Site, ItemOption? Item, float Score, float EtrSeconds);

/// <summary>
/// Resultado da seleção. <c>Ranked</c> traz os candidatos viáveis da faixa vencedora, em ordem de pontuação;
/// <c>Rejected</c>, cada rejeição com o motivo. <c>Escalation</c> chega na Task 16. <c>Viable</c>: todos os viáveis, de
/// qualquer faixa. <c>Waiting</c>: sem escolha agora porque uma opção melhor sai da janela de nova dose em segundos.
/// </summary>
public sealed record Selection(Candidate? Chosen, IReadOnlyList<Candidate> Ranked, IReadOnlyList<(string Id, string Reason)> Rejected, string? Escalation = null,
    IReadOnlyList<Candidate>? Viable = null, bool Waiting = false);
