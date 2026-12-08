namespace NtcsBotAi.Core;

/// <summary>Uma condição achada num local do corpo, com a ameaça de 0 (ausente) a 1.</summary>
public sealed record Finding(string ConditionId, Tier Tier, BodySite Site, float Threat);
