using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

/// <summary>Monta pacientes para os testes (05 §5: a única forma de criar snapshots na suíte).</summary>
public sealed class Snap
{
    private readonly int id;
    private readonly List<AfflictionReading> readings = [];
    private bool alive = true, conscious = true, outside, unsafeHull, recentlyIncapacitated, suitWithoutAir;
    private BloodGroup? bloodGroup;

    private Snap(int id) => this.id = id;

    public static Snap Patient(int id = 1) => new(id);

    public Snap With(string affliction, BodySite site, float strength)
    {
        readings.Add(new AfflictionReading(affliction, site, strength));
        return this;
    }

    public Snap WithBody(string affliction, float strength) => With(affliction, BodySite.Body, strength);

    public Snap Unconscious() { conscious = false; return this; }

    /// <summary>Acordado agora, mas incapacitado há poucos segundos (oscilação da consciência).</summary>
    public Snap RecentlyIncapacitated() { recentlyIncapacitated = true; return this; }

    public Snap Dead() { alive = false; conscious = false; return this; }

    public Snap Outside() { outside = true; return this; }

    public Snap UnsafeHull() { unsafeHull = true; return this; }

    public Snap SuitWithoutAir() { suitWithoutAir = true; return this; }

    public Snap WithBloodGroup(BloodGroup group) { bloodGroup = group; return this; }

    public PatientSnapshot At(double time = 0) =>
        new(id, time, new Vitals(alive, conscious, Oxygen: 100, OutsideSub: outside, InUnsafeHull: unsafeHull, RecentlyIncapacitated: recentlyIncapacitated || !conscious, SuitWithoutAir: suitWithoutAir), readings, bloodGroup);
}
