namespace NtcsBotAi.Core;

/// <summary>Dupla médico × paciente: a chave da posse, das reservas e da memória de falhas.</summary>
public readonly record struct AssignmentKey(int MedicId, int PatientId);
