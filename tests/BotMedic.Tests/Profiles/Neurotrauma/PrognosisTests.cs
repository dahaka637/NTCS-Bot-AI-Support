using BotMedic.Core;
using BotMedic.Profiles.Neurotrauma;

namespace BotMedic.Tests;

public static class PrognosisTests
{
    private static readonly NeurotraumaProfile Nt = new();

    public static void ArrestNearBrainDeath_IsExpectant()
    {
        // Parada cardíaca com dano neurológico 170: ~30 s até 200, e reverter a parada leva ~40 s.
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
        // Parada respiratória com dano 180: ~20 s, e o Ambu reverte em ~10 s.
        Check.False(Nt.Prognose(Snap.Patient().WithBody("respiratoryarrest", 100).WithBody("neurotrauma", 180).At()).Expectant);
    }
}
