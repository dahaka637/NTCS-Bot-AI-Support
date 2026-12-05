namespace BotMedic.Core;

/// <summary>Um pacote de protocolos de um domínio (hemorragia, circulação...): condições e intervenções.</summary>
public interface IProtocolPack
{
    string Id { get; }
    IReadOnlyList<ConditionDef> Conditions { get; }
    IReadOnlyList<InterventionDef> Interventions { get; }
}
