namespace NtcsBotAi.Core;

public enum HoldAction { Proceed, Pause, HandOver, Stop }

/// <summary>
/// O que o cirurgião bot faz quando o paciente fica intocável no meio da cirurgia (desenho da cirurgia §7.3): a ordem Aguardar
/// para na hora e entrega ao jogador; o jogador que avançou as etapas assumiu; o jogador só selecionando, pausa ao lado, salvo
/// com o choque crítico (aí segue, e o passo fecha).
/// </summary>
public static class SurgeryHold
{
    public static HoldAction Decide(bool playerSelecting, bool playerAdvancedStages, bool waitOrder, bool shockCritical, bool immediateThreat = false) =>
        waitOrder ? HoldAction.Stop
        : playerAdvancedStages ? HoldAction.HandOver
        : playerSelecting && !shockCritical && !immediateThreat ? HoldAction.Pause
        : HoldAction.Proceed;
}
