namespace NtcsBotAi.Core;

/// <summary>Quem o bot pode atender: ninguém, só a si, só ameaças à vida dos outros, ou tudo.</summary>
public enum Mandate { None, SelfOnly, LifeSavingOnly, Full }

/// <summary>Situação do bot que decide o mandato.</summary>
public readonly record struct DutyState(bool IsMedic, bool HasRescueOrder, bool HasWaitOrder, bool InCombat, bool InDanger,
    bool Conscious, bool OutsideSub, bool HasDivingProtection);

/// <summary>Configurações do NtcsBotAi que a política lê; o plugin as traz do menu do jogo.</summary>
public sealed record NtcsBotAiOptions(bool NonMedicLifeSaving = true, bool SelfCare = true);

/// <summary>Regra única do mandato (02 §6.3).</summary>
public static class MandatePolicy
{
    public static Mandate For(DutyState duty, NtcsBotAiOptions options)
    {
        var mandate = Raw(duty, options);
        return mandate == Mandate.SelfOnly && !options.SelfCare ? Mandate.None : mandate;
    }

    private static Mandate Raw(DutyState duty, NtcsBotAiOptions options) =>
        !duty.Conscious || duty.InDanger ? Mandate.None :
        duty.OutsideSub && !duty.HasDivingProtection ? Mandate.None :
        duty.HasRescueOrder ? Mandate.Full :
        duty.HasWaitOrder ? Mandate.SelfOnly :
        duty.IsMedic ? Mandate.Full :
        // Ajuda de não-médicos só dentro do sub (02 §6.4).
        duty.OutsideSub ? Mandate.None :
        duty.InCombat ? Mandate.SelfOnly :
        options.NonMedicLifeSaving ? Mandate.LifeSavingOnly : Mandate.SelfOnly;
}
