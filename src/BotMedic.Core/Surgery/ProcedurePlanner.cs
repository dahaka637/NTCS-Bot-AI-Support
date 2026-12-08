namespace BotMedic.Core;

public enum PlanKind { Step, Maturing, Done }

public readonly record struct PlanState(PlanKind Kind, ProcedureStep? Step);

/// <summary>Próxima etapa de um procedimento a partir do estado do paciente (desenho §7.1).</summary>
public static class ProcedurePlanner
{
    public static PlanState Next(ProcedureDef procedure, PatientSnapshot patient, BodySite site)
    {
        var indicated = procedure.Indicated(patient, site);
        var open = procedure.Open(patient, site);
        if (!indicated) return open ? new PlanState(PlanKind.Step, Close(procedure)) : new PlanState(PlanKind.Done, null);
        foreach (var step in procedure.Steps)
        {
            if (step.Done(patient, site)) continue;
            return new PlanState(step.Ready(patient, site) ? PlanKind.Step : PlanKind.Maturing, step);
        }
        return new PlanState(PlanKind.Done, null);
    }

    /// <summary>A etapa que fecha (sutura): também o fim de emergência de um procedimento interrompido.</summary>
    public static ProcedureStep Close(ProcedureDef procedure) => procedure.Steps[^1];

    /// <summary>
    /// A ação em <paramref name="acted"/> teve efeito no paciente: o plano saiu dela, ou ela se repete mas avançou
    /// (<paramref name="progressBefore"/> é a medida da etapa antes da ação).
    /// </summary>
    public static bool TookEffect(ProcedureStep acted, float progressBefore, PlanState now, PatientSnapshot patient, BodySite site) =>
        now.Step?.Id != acted.Id || acted.Progress is { } progress && progress(patient, site) > progressBefore;
}
