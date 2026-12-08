namespace NtcsBotAi.Core;

/// <summary>
/// Leitura imutável de um paciente num instante. Leitura ausente vale 0.
/// Leituras repetidas do mesmo par (affliction, local) ficam com a maior.
/// </summary>
public sealed class PatientSnapshot(int patientId, double time, Vitals vitals, IEnumerable<AfflictionReading> readings, BloodGroup? bloodGroup = null)
{
    private readonly Dictionary<(string Id, BodySite Site), float> strengths = Index(readings);

    public int PatientId { get; } = patientId;

    /// <summary>Instante da leitura, em segundos de jogo.</summary>
    public double Time { get; } = time;

    public Vitals Vitals { get; } = vitals;

    /// <summary>Preenchido por quem monta o snapshot, pelo mapeamento do perfil; <c>null</c> = desconhecido.</summary>
    public BloodGroup? BloodGroup { get; } = bloodGroup;

    public float Get(string id, BodySite site) => strengths.GetValueOrDefault((id, site));

    /// <summary>Todas as leituras (uma por affliction e local), para diagnóstico.</summary>
    public IEnumerable<AfflictionReading> Readings => strengths.Select(kv => new AfflictionReading(kv.Key.Id, kv.Key.Site, kv.Value));

    /// <summary>Força no corpo inteiro (<see cref="BodySite.Body"/>).</summary>
    public float Body(string id) => Get(id, BodySite.Body);

    /// <summary>Maior força da affliction em qualquer local; 0 se ausente.</summary>
    public float Max(string id)
    {
        var max = 0f;
        foreach (var ((key, _), strength) in strengths)
            if (key == id && strength > max) max = strength;
        return max;
    }

    /// <summary>Locais onde a affliction tem pelo menos <paramref name="min"/>, na ordem de <see cref="BodySite"/>.</summary>
    public IEnumerable<BodySite> SitesWith(string id, float min = 0.01f) =>
        Enum.GetValues<BodySite>().Where(site => Get(id, site) >= min);

    private static Dictionary<(string, BodySite), float> Index(IEnumerable<AfflictionReading> readings)
    {
        var index = new Dictionary<(string, BodySite), float>();
        foreach (var r in readings)
            index[(r.Id, r.Site)] = Math.Max(r.Strength, index.GetValueOrDefault((r.Id, r.Site)));
        return index;
    }
}
