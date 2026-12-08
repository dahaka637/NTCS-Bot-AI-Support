namespace NtcsBotAi.Core;

/// <summary>
/// Ordem Aguardar (ADR-0018, revista na ADR-0020): o bot fica intocável para os outros, para não atrapalhar quem o jogador atende.
/// Cede só na emergência que ele não resolve sozinho: incapacitado, com ameaça imediata e sem jogador o atendendo.
/// </summary>
public static class WaitOrderPolicy
{
    public static bool Yields(bool incapacitated, float maxThreat, bool playerAttending) =>
        incapacitated && maxThreat >= TreatmentSelector.ImmediateThreat && !playerAttending;
}
