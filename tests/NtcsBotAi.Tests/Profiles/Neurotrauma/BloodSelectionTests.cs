using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class BloodSelectionTests
{
    private static PatientSnapshot Loss(BloodGroup? g)
    {
        var s = Snap.Patient().WithBody("bloodloss", 50);
        return (g is null ? s : s.WithBloodGroup(g.Value)).At();
    }

    public static void UnknownType_OnlyONegativeCandidate()
    {
        var r = Sel(Loss(null), Fx.Medic(), Fx.InHand("bloodpacko_positive"), Fx.InWorld("antibloodloss2", 10));
        Check.Equal("antibloodloss2", r.Chosen!.Item!.ItemId);
    }

    public static void IncompatiblePack_NeverChosen() =>
        Check.Null(Sel(Loss(BloodGroup.APos), Fx.Medic(), Fx.InHand("bloodpackb_positive")).Chosen);

    public static void ContaminatedPack_RankedBelowClean()
    {
        var r = Sel(Loss(BloodGroup.OPos), Fx.Medic(), Fx.InHand("bloodpacko_positive", tags: ["sepsis"]), Fx.InWorld("bloodpacko_positive", 3, entityId: 201));
        Check.Equal(201, r.Chosen!.Item!.ItemEntityId);
    }
}
