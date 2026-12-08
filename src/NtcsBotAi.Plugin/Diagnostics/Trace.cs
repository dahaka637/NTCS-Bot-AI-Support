using Barotrauma;

namespace NtcsBotAi;

/// <summary>Decisões recentes de cada médico, para o <c>ntcsbotai why</c>. Decisão sem trace é bug (I-14).</summary>
internal sealed class Trace
{
    private const int EntriesPerMedic = 64;

    private readonly Dictionary<int, Queue<string>> byMedic = new();
    private readonly Dictionary<int, (int PatientId, string Message)> lastByMedic = new();

    /// <summary>Registra uma decisão; repetições seguidas iguais (ex.: o mesmo veto a cada atualização de alvos) viram uma só.</summary>
    internal void Add(int medicId, int patientId, string message)
    {
        if (lastByMedic.TryGetValue(medicId, out var last) && last == (patientId, message)) return;
        lastByMedic[medicId] = (patientId, message);
        if (!byMedic.TryGetValue(medicId, out var ring)) byMedic[medicId] = ring = new Queue<string>(EntriesPerMedic);
        if (ring.Count == EntriesPerMedic) ring.Dequeue();
        ring.Enqueue($"{RoundCoordinator.Now:0.0} s, {NameOf(patientId)}: {message}");
    }

    internal IReadOnlyList<string> ForMedic(int medicId) => byMedic.TryGetValue(medicId, out var ring) ? ring.ToList() : [];

    internal static string NameOf(int characterId) =>
        Entity.FindEntityByID((ushort)characterId) is Character character ? character.Name : $"#{characterId}";
}
