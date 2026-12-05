namespace BotMedic.Core;

/// <summary>O socorrista, como a seleção o vê. <c>SimplePhysics</c> é do socorrista (longe dos jogadores, sem animação de RCP).</summary>
public sealed record MedicProfile(int MedicId, float MedicalSkill, bool IsMedic, bool SimplePhysics, bool? VanillaSkillCheck, bool Restricted = false);
