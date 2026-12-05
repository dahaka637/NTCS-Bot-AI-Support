namespace BotMedic.Core;

/// <summary>O que a avaliação de uma condição pode ver: o paciente e quando foi a última parada cardíaca.</summary>
public readonly record struct ClinicalContext(PatientSnapshot Patient, double? LastArrestAt);

/// <summary>
/// Condição clínica de um perfil: onde ocorre, quais afflictions do mod ela lê e a ameaça num local (0 = ausente, até 1).
/// </summary>
public sealed record ConditionDef(string Id, Tier Tier, BodySite[] Sites, string[] RequiredAfflictionIds, Func<ClinicalContext, BodySite, float> Threat);
