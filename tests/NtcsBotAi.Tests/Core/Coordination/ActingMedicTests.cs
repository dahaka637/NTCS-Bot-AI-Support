using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class ActingMedicTests
{
    private static CrewMember C(int id, float skill, bool medic = false, bool available = true) => new(id, medic, available, skill);

    public static void NoMedic_HighestSkillChosen() =>
        Check.Equal(2, ActingMedic.Choose([C(1, 20), C(2, 45), C(3, 30)], current: null));

    public static void AvailableMedic_NoActing() =>
        Check.Equal(null, ActingMedic.Choose([C(1, 20), C(2, 80, medic: true)], current: 1));

    public static void UnavailableMedic_ActingChosen() =>
        Check.Equal(1, ActingMedic.Choose([C(1, 20), C(2, 80, medic: true, available: false)], current: null));

    public static void Current_KeptWithinMargin() =>
        Check.Equal(1, ActingMedic.Choose([C(1, 30), C(2, 40)], current: 1));

    public static void Current_ReplacedBeyondMargin() =>
        Check.Equal(2, ActingMedic.Choose([C(1, 30), C(2, 41)], current: 1));

    public static void UnavailableCurrent_Replaced() =>
        Check.Equal(2, ActingMedic.Choose([C(1, 60, available: false), C(2, 10)], current: 1));

    public static void Tie_LowestId() =>
        Check.Equal(3, ActingMedic.Choose([C(5, 30), C(3, 30)], current: null));

    public static void NobodyAvailable_None() =>
        Check.Equal(null, ActingMedic.Choose([C(1, 30, available: false)], current: null));
}
