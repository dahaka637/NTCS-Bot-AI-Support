using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class BloodTests
{
    public static void ONegative_DonatesToAll()
    {
        foreach (var recipient in Enum.GetValues<BloodGroup>()) Check.True(Blood.CanReceive(recipient, BloodGroup.ONeg), $"{recipient}");
    }

    public static void APositive_CannotReceiveB() => Check.False(Blood.CanReceive(BloodGroup.APos, BloodGroup.BPos));

    public static void RhNegative_CannotReceiveRhPositive() => Check.False(Blood.CanReceive(BloodGroup.ABNeg, BloodGroup.OPos));

    public static void UnknownGroup_WhenNotProvided() => Check.Null(Snap.Patient().At().BloodGroup);
}
