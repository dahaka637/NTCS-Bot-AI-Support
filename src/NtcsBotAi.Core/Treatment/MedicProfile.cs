namespace NtcsBotAi.Core;

/// <summary>
/// O socorrista, como a seleção o vê. <c>SimplePhysics</c> é do socorrista (longe dos jogadores, sem animação de RCP).
/// <c>LifeSavingOnly</c>: não-médico socorrendo outro; só trata o que ameaça a vida (02 §6.5).
/// </summary>
public sealed record MedicProfile(int MedicId, float MedicalSkill, bool IsMedic, bool SimplePhysics, bool? VanillaSkillCheck, bool Restricted = false,
    bool LifeSavingOnly = false);
