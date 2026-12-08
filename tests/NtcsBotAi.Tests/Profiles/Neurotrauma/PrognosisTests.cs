using NtcsBotAi.Core;
using NtcsBotAi.Profiles.Neurotrauma;

namespace NtcsBotAi.Tests;

public static class PrognosisTests
{
    private static readonly NeurotraumaProfile Nt = new();

    public static void ArrestNearBrainDeath_IsExpectant()
    {
        // Cardiac arrest with neurological damage 170: ~30 s to 200, and reversing the arrest takes ~40 s.
        var p = Nt.Prognose(Snap.Patient().WithBody("cardiacarrest", 100).WithBody("neurotrauma", 170).At());
        Check.Near(30, p.SecondsToDeath);
        Check.True(p.Expectant);
    }

    public static void EarlyArrest_IsNotExpectant() =>
        Check.False(Nt.Prognose(Snap.Patient().WithBody("cardiacarrest", 100).WithBody("neurotrauma", 10).At()).Expectant);

    public static void BleedingWithoutHypoxemia_HasNoBrainClock() =>
        Check.True(float.IsPositiveInfinity(Nt.Prognose(Snap.Patient().With("arterialcut", BodySite.LeftArm, 50).At()).SecondsToDeath));

    public static void ApneaNearBrainDeath_StillSalvageable()
    {
        // Respiratory arrest with damage 180: ~20 s, and the BVM reverses it in ~10 s.
        Check.False(Nt.Prognose(Snap.Patient().WithBody("respiratoryarrest", 100).WithBody("neurotrauma", 180).At()).Expectant);
    }

    public static void ArrestIsUnconscious_EvenIfGameSaysAwake()
    {
        // Under NT, the vitality of someone in arrest oscillates around 0 and the game sometimes says "conscious".
        Check.True(Nt.Unconscious(Snap.Patient().WithBody("cardiacarrest", 100).At()));
        Check.False(Nt.Unconscious(Snap.Patient().With("bleeding", BodySite.LeftArm, 30).At()));
    }
}
