namespace BotMedic.Core;

/// <summary>Estado geral do paciente. A simple physics é do socorrista (<c>MedicProfile</c>), não do paciente.</summary>
public readonly record struct Vitals(bool Alive, bool Conscious, float Oxygen, bool OutsideSub, bool InUnsafeHull);
