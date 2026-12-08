using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

/// <summary>Relato do usuário: paciente morrendo e o médico ignorando. A ordem Aguardar não pode deixar morrer quem não se ajuda.</summary>
public static class WaitOrderPolicyTests
{
    public static void IncapacitatedImmediateUnattended_Yields() =>
        Check.True(WaitOrderPolicy.Yields(incapacitated: true, maxThreat: 1, playerAttending: false));

    public static void Conscious_Holds() => Check.False(WaitOrderPolicy.Yields(incapacitated: false, maxThreat: 1, playerAttending: false));

    public static void NotImmediate_Holds() => Check.False(WaitOrderPolicy.Yields(incapacitated: true, maxThreat: 0.6f, playerAttending: false));

    public static void PlayerAttending_Holds() => Check.False(WaitOrderPolicy.Yields(incapacitated: true, maxThreat: 1, playerAttending: true));
}
