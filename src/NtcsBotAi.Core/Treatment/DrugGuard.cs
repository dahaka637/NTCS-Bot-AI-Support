namespace NtcsBotAi.Core;

/// <summary>
/// A mesma droga dada fora da seleção de primeiros socorros (a analgesia da cirurgia) passa pelas mesmas travas: o bloqueio de cada
/// intervenção que a usa, a janela de nova dose e a entrega pendente no histórico. Drogas sistêmicas: local Body.
/// </summary>
public static class DrugGuard
{
    public static string? Refusal(Catalog catalog, string itemId, PatientSnapshot patient, MedicProfile medic, DoseHistory history, double now)
    {
        foreach (var def in catalog.Interventions.Where(i => i.ItemIds.Contains(itemId)))
        {
            if (def.Blocker(new BlockerContext(patient, BodySite.Body, null, medic)) is { } blocker) return blocker;
            if (history.IsLockedOut(patient.PatientId, def.Id, BodySite.Body, def.RedoseSeconds, now) || history.ExposurePending(patient.PatientId, def.Id, now))
                return "dose recente";
        }
        return null;
    }

    /// <summary>A intervenção dos primeiros socorros que usa a droga, para registrar a dose no mesmo histórico.</summary>
    public static InterventionDef? InterventionFor(Catalog catalog, string itemId) => catalog.Interventions.FirstOrDefault(i => i.ItemIds.Contains(itemId));
}
