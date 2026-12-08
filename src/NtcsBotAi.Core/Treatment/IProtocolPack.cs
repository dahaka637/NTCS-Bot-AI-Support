namespace NtcsBotAi.Core;

/// <summary>Um pacote de protocolos de um domínio (hemorragia, circulação...): condições e intervenções.</summary>
public interface IProtocolPack
{
    string Id { get; }
    IReadOnlyList<ConditionDef> Conditions { get; }
    IReadOnlyList<InterventionDef> Interventions { get; }

    /// <summary>Cirurgias do pacote (desenho da cirurgia §7.1).</summary>
    IReadOnlyList<ProcedureDef> Procedures => [];

    /// <summary>Afecções de etapa cirúrgica: um local com alguma delas está em cirurgia, e os primeiros socorros ficam fora dele.</summary>
    IReadOnlyList<string> SurgicalStageIds => [];
}
