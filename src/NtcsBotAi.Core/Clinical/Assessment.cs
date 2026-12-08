namespace NtcsBotAi.Core;

/// <summary>Avaliação de um paciente: achados (por grupo e depois ameaça decrescente), ameaça máxima e categoria de triagem.</summary>
public sealed record Assessment(PatientSnapshot Snapshot, IReadOnlyList<Finding> Findings, float MaxThreat, TriageCategory Category, Prognosis? Prognosis = null);
