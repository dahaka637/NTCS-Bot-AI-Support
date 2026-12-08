using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class SurgeryHoldTests
{
    public static void WaitOrder_Stops() =>
        Check.Equal(HoldAction.Stop, SurgeryHold.Decide(playerSelecting: true, playerAdvancedStages: true, waitOrder: true, shockCritical: false));

    public static void PlayerAdvanced_HandsOver() =>
        Check.Equal(HoldAction.HandOver, SurgeryHold.Decide(playerSelecting: true, playerAdvancedStages: true, waitOrder: false, shockCritical: false));

    public static void PlayerSelecting_Pauses() =>
        Check.Equal(HoldAction.Pause, SurgeryHold.Decide(playerSelecting: true, playerAdvancedStages: false, waitOrder: false, shockCritical: false));

    public static void Nothing_Proceeds() =>
        Check.Equal(HoldAction.Proceed, SurgeryHold.Decide(playerSelecting: false, playerAdvancedStages: false, waitOrder: false, shockCritical: false));

    public static void PlayerSelecting_ButShockCritical_Proceeds() =>
        Check.Equal(HoldAction.Proceed, SurgeryHold.Decide(playerSelecting: true, playerAdvancedStages: false, waitOrder: false, shockCritical: true));

    // o jogador só olhando a ficha não segura o cirurgião diante de uma parada.
    public static void PlayerSelecting_ButImmediateThreat_Proceeds() =>
        Check.Equal(HoldAction.Proceed, SurgeryHold.Decide(playerSelecting: true, playerAdvancedStages: false, waitOrder: false, shockCritical: false, immediateThreat: true));
}
