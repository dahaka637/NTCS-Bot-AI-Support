namespace NtcsBotAi.Core;

/// <summary>Tipo sanguíneo ABO/Rh. O mapeamento de IDs do mod para o grupo é do perfil.</summary>
public enum BloodGroup { ONeg, OPos, ANeg, APos, BNeg, BPos, ABNeg, ABPos }

/// <summary>Compatibilidade de transfusão de concentrado de hemácias.</summary>
public static class Blood
{
    [Flags]
    private enum Antigen { None = 0, A = 1, B = 2, Rh = 4 }

    /// <summary>Verdadeiro se todo antígeno do doador também existe no receptor.</summary>
    public static bool CanReceive(BloodGroup recipient, BloodGroup donor) => (Antigens(donor) & ~Antigens(recipient)) == 0;

    private static Antigen Antigens(BloodGroup group) => group switch
    {
        BloodGroup.ONeg => Antigen.None,
        BloodGroup.OPos => Antigen.Rh,
        BloodGroup.ANeg => Antigen.A,
        BloodGroup.APos => Antigen.A | Antigen.Rh,
        BloodGroup.BNeg => Antigen.B,
        BloodGroup.BPos => Antigen.B | Antigen.Rh,
        BloodGroup.ABNeg => Antigen.A | Antigen.B,
        BloodGroup.ABPos => Antigen.A | Antigen.B | Antigen.Rh,
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
    };
}
