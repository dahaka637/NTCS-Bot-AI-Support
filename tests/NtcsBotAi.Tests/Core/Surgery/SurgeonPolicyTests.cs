using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class SurgeonPolicyTests
{
    private static SurgeonCandidate Medic(int id, float skill, bool available = true) => new(id, IsMedicByJob: true, skill, available);
    private static SurgeonCandidate Crew(int id, float skill, bool available = true) => new(id, IsMedicByJob: false, skill, available);

    private static bool Can(SurgeonCandidate who, bool playerMedic = false, params SurgeonCandidate[] crew) =>
        SurgeonPolicy.CanOperate(who, [who, .. crew], playerMedic);

    public static void AblePlayerMedic_NobodyOperates() => Check.False(Can(Medic(1, 70), playerMedic: true));

    public static void NtcsBotAi_Operates() => Check.True(Can(Medic(1, 45)));

    public static void NonMedic_LowSkill_NoMedic_DoesNot() => Check.False(Can(Crew(2, 35)));

    public static void NonMedic_HighSkill_NoMedic_Operates() => Check.True(Can(Crew(2, 60)));

    public static void NonMedic_HighSkill_WithMedic_OnlyIfAbove()
    {
        Check.False(Can(Crew(2, 65), false, Medic(1, 70)));
        Check.True(Can(Crew(2, 75), false, Medic(1, 70)));
    }

    public static void UnavailableMedic_DoesNotCount() => Check.True(Can(Crew(2, 60), false, Medic(1, 70, available: false)));

    public static void Unavailable_NeverOperates() => Check.False(Can(Medic(1, 80, available: false)));
}
