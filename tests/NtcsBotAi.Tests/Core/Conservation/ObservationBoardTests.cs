using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

/// <summary>The board with a synthetic self-limiting condition: "scratch" enters at 5 or less and stays below 8.</summary>
public static class ObservationBoardTests
{
    private static readonly ConditionDef[] Conditions =
    [
        new("scratch", Tier.O, [BodySite.LeftArm], ["scratch"], (ctx, site) => ctx.Patient.Get("scratch", site) > 0 ? 0.3f : 0),
        new("pain", Tier.O, [BodySite.Body], ["pain"], (ctx, _) => ctx.Patient.Body("pain") > 0 ? 0.3f : 0),
    ];

    private static readonly ObservationRule[] Rules =
    [
        new()
        {
            ConditionId = "scratch", RequiredAfflictionIds = ["scratch"],
            Check = (ctx, site) => ScratchVerdict(ctx.Patient.Get("scratch", site)),
            Recovery = (_, _) => (100f, 10f),
        },
        new()
        {
            ConditionId = "pain", RequiredAfflictionIds = ["pain"], TrackedEpisodes = ["pain"],
            Check = (ctx, _) => ObservationVerdict.From("isolated", ctx.Episodes("pain", 10) > 1 ? "repeated" : null, ctx.Episodes("pain", 10) > 1 ? "repeated" : null),
        },
    ];

    private static ObservationVerdict ScratchVerdict(float s) => ObservationVerdict.From($"scratch {s}", s > 5 ? $"scratch {s}" : null, s >= 8 ? $"scratch {s}" : null);

    private static IReadOnlyList<ObservationChange> Read(ObservationBoard board, float scratch, double t, float pain = 0)
    {
        var snapshot = Snap.Patient().With("scratch", BodySite.LeftArm, scratch).WithBody("pain", pain).At(t);
        return board.Update(Assessor.Assess(snapshot, Conditions, null), null, isPlayer: false, Rules, t);
    }

    private static ObservationState? Scratch(ObservationBoard board) => board.Of(1).GetValueOrDefault(("scratch", BodySite.LeftArm));

    public static void Pending_ThenObserving_AfterStabilityWindow()
    {
        var board = new ObservationBoard();
        Check.Equal(ObservationEvent.Started, Read(board, 4, 0).Single().Event);
        Check.Equal(ObservationStatus.Pending, Scratch(board)!.Status);
        Check.Equal(0, Read(board, 4, 5).Count);
        Check.Equal(ObservationStatus.Pending, Scratch(board)!.Status);
        Check.Equal(ObservationEvent.Confirmed, Read(board, 4, ObservationBoard.StabilitySeconds).Single().Event);
        Check.Equal(ObservationStatus.Observing, Scratch(board)!.Status);
    }

    public static void Pending_BreaksOnAFailedEntryCheck()
    {
        var board = new ObservationBoard();
        Read(board, 4, 0);
        var change = Read(board, 6, 3).Single();
        Check.Equal(ObservationEvent.Ended, change.Event);
        Check.False(change.WasObserving);
        Check.Null(Scratch(board));
        // Back inside: the window starts over.
        Read(board, 4, 4);
        Read(board, 4, 13);
        Check.Equal(ObservationStatus.Pending, Scratch(board)!.Status);
    }

    public static void Observing_StaysInsideHysteresis_EndsAboveStay()
    {
        var board = new ObservationBoard();
        Read(board, 4, 0);
        Read(board, 4, 10);
        Check.Equal(0, Read(board, 7, 11).Count);
        Check.Equal(ObservationStatus.Observing, Scratch(board)!.Status);
        var change = Read(board, 8, 12).Single();
        Check.Equal(ObservationEvent.Ended, change.Event);
        Check.True(change.WasObserving);
        Check.Equal("scratch 8", change.Reason);
    }

    public static void HealedFinding_EndsAsResolved()
    {
        var board = new ObservationBoard();
        Read(board, 4, 0);
        Read(board, 4, 10);
        var change = Read(board, 0, 11).Single();
        Check.Equal("resolved", change.Reason);
        Check.True(change.WasObserving);
        Check.Equal(0, board.Of(1).Count);
    }

    public static void SavedSeconds_FromRecoveryEstimate()
    {
        var board = new ObservationBoard();
        Read(board, 4, 0);
        Check.Near(90, Scratch(board)!.SavedSeconds);
    }

    public static void Episodes_RepeatedFlaresLeaveObservation()
    {
        var board = new ObservationBoard();
        Read(board, 0, 0, pain: 2);
        Check.Equal(ObservationStatus.Pending, board.Of(1)[("pain", BodySite.Body)].Status);
        // Read twice within a second: the same flare.
        Read(board, 0, 0.5, pain: 2);
        Check.True(board.Of(1).ContainsKey(("pain", BodySite.Body)));
        // A second flare inside the window: an ongoing cause.
        Read(board, 0, 3, pain: 2);
        Check.False(board.Of(1).ContainsKey(("pain", BodySite.Body)));
    }

    public static void Forget_DropsEverything()
    {
        var board = new ObservationBoard();
        Read(board, 4, 0);
        board.Forget(1);
        Check.Equal(0, board.Of(1).Count);
    }
}
