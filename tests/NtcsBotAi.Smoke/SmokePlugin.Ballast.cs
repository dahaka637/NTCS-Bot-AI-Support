using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Ballast mode (NTCSBOTAI_SMOKE=ballast): a crew member faints (cardiac arrest) inside a ballast tank, which the harness
/// keeps half full of water. The bots stay in simplified physics (no players on the server), and nobody gets a suit:
/// the medic must fetch equipment, turn on full physics and drag the patient to a dry hull.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double BallastSeconds = 150;
    private const float BallastWater = 0.6f;

    private static readonly bool BallastMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") == "ballast";

    private Character? ballastPatient;
    private Hull? ballastHull;
    private double ballastAt = -1;
    private double ballastFaintedAt = -1;
    private double nextBallastReport;
    private readonly HashSet<string> seenBallastTrace = [];

    private void StartBallast(double now)
    {
        ballastPatient = Crew().FirstOrDefault();
        ballastHull = Hull.HullList.Where(h => h.Submarine == Submarine.MainSub && h.IsWetRoom && h.Rect.Height >= 100)
            .MaxBy(h => h.Volume);
        if (ballastPatient is null || ballastHull is null)
        {
            Say($"ballast: INCONCLUSIVE, patient {ballastPatient?.Name ?? "none"}, tank {ballastHull?.DisplayName ?? "none"}");
            Finish();
            return;
        }
        // Awake, they would leave the tank on their own: first they faint (cardiac arrest), then go to the tank.
        Say($"ballast: {StartArrest(ballastPatient)}; medics: {string.Join(", ", Bots().Where(IsMedic).Select(m => m.Name))}");
        ballastAt = now;
        nextBallastReport = now + 5;
    }

    private void TickBallast(double now)
    {
        if (ballastPatient is not { } patient || ballastHull is not { } hull) return;
        var t = now - ballastAt;
        // The water stays half full while the patient is there (the ballast pumps would empty the tank).
        if (patient.CurrentHull == hull) hull.WaterVolume = Math.Max(hull.WaterVolume, hull.Volume * BallastWater);
        if (ballastFaintedAt < 0)
        {
            if (!patient.IsIncapacitated) return;
            ballastFaintedAt = now;
            patient.TeleportTo(new Vector2(hull.WorldPosition.X, hull.WorldRect.Y - hull.Rect.Height + 60));
            hull.WaterVolume = Math.Max(hull.WaterVolume, hull.Volume * BallastWater);
            Say($"ballast: {patient.Name} fainted at t={t:0} s and went to {hull.DisplayName} (water {hull.WaterPercentage:0}%)");
            return;
        }
        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name)))
                if ((line.Contains("assigned") || line.Contains("secure") || line.Contains("carry") || line.Contains("safe") || line.Contains("veto")
                        || line.Contains("unreachable") || line.Contains("step Secure") || line.Contains("applied")) && seenBallastTrace.Add($"{bot.ID}|{line}"))
                    Say($"ballast: [{bot.Name}] {line}");
        if (now >= nextBallastReport)
        {
            nextBallastReport = now + 10;
            var medic = Bots().Where(IsMedic).MinBy(m => Vector2.Distance(m.WorldPosition, patient.WorldPosition));
            Say($"ballast: t={t:0} s: {patient.Name} {(patient.IsDead ? "DEAD" : "alive")}, in {patient.CurrentHull?.DisplayName} (water {patient.CurrentHull?.WaterPercentage:0}%, ballast {patient.CurrentHull?.IsWetRoom}), head in water {patient.AnimController.HeadInWater}"
                + (medic is null ? "" : $"; medic {medic.Name} {Vector2.Distance(medic.WorldPosition, patient.WorldPosition) / 100:0} m away, suit {HumanAIController.HasDivingSuit(medic) || HumanAIController.HasDivingMask(medic)}, simplified physics {medic.AnimController.SimplePhysicsEnabled}, holding {medic.SelectedCharacter?.Name ?? "nobody"}"));
        }
        var outside = patient.CurrentHull is { IsWetRoom: false, WaterPercentage: < 10 };
        if (now - ballastFaintedAt >= BallastSeconds || patient.IsDead || outside && now - ballastFaintedAt > 5)
        {
            Say($"ballast: END at t={t:0} s: {patient.Name} {(patient.IsDead ? "DEAD" : "alive")}, in {patient.CurrentHull?.DisplayName}, outside the ballast and dry: {outside}");
            Finish();
        }
    }
}
