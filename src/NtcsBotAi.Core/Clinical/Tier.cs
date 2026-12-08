namespace NtcsBotAi.Core;

/// <summary>Grupo clínico de uma condição; dá o peso da ameaça na seleção (03 §3).</summary>
public enum Tier { M, A, R, C, D, O, K, X }

/// <summary>Categoria de triagem do paciente, da mais leve à mais grave.</summary>
public enum TriageCategory { None, Minor, Delayed, Urgent, Immediate }
