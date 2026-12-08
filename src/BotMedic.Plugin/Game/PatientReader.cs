using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

/// <summary>Lê um personagem do jogo para um <see cref="PatientSnapshot"/> do Core.</summary>
internal static class PatientReader
{
    /// <summary>Aproximação até a Task 17: compartimento alagado ou quase sem oxigênio.</summary>
    private const float UnsafeWaterPercentage = 50;
    private const float UnsafeOxygenPercentage = 30;

    internal static PatientSnapshot Read(Character character, double now)
    {
        var health = character.CharacterHealth;
        var readings = new List<AfflictionReading>();
        BloodGroup? bloodGroup = null;
        foreach (var affliction in health.GetAllAfflictions())
        {
            var id = affliction.Identifier.Value;
            var limb = health.GetAfflictionLimb(affliction);
            readings.Add(new AfflictionReading(id, limb is null ? BodySite.Body : LimbMap.ToSite(limb.type), affliction.Strength));
            bloodGroup ??= Runtime.Profile?.BloodGroupOfAffliction(id);
        }
        var hull = character.CurrentHull;
        var vitals = new Vitals(!character.IsDead, !character.IsUnconscious, character.Oxygen, OutsideSub: hull is null,
            InUnsafeHull: hull is not null && (hull.WaterPercentage > UnsafeWaterPercentage || hull.OxygenPercentage < UnsafeOxygenPercentage),
            RecentlyIncapacitated: Runtime.Round?.RecentlyIncapacitated(character, now) ?? character.IsIncapacitated);
        return new PatientSnapshot(character.ID, now, vitals, readings, bloodGroup);
    }
}
