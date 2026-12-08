namespace NtcsBotAi.Core;

/// <summary>Força de uma affliction num local do corpo, como o jogo a reporta (0 a 100 na maioria das afflictions).</summary>
public readonly record struct AfflictionReading(string Id, BodySite Site, float Strength);
