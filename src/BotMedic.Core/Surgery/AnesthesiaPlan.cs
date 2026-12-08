namespace BotMedic.Core;

public enum AnesthesiaAction { Ready, Wait, GiveAnalgesic, GiveAnesthetic, Unavailable }

/// <summary>
/// Preparo do paciente antes de cada etapa que abre ou mexe (desenho da cirurgia §7.4): inconsciente, com anestesia segura ou,
/// num procedimento curto, com analgesia, opera. O curto vai com analgésico (o anestésico é raro); o longo acordado só com
/// anestésico, esperando ele agir.
/// </summary>
public static class AnesthesiaPlan
{
    public static AnesthesiaAction Decide(ISurgeryProfile profile, PatientSnapshot patient, bool unconscious, bool shortProcedure, bool hasAnesthetic,
        bool hasAnalgesic)
    {
        var canOperate = profile.CanOperateOn(patient);
        if (canOperate && (unconscious || shortProcedure || profile.AnesthesiaSafe(patient))) return AnesthesiaAction.Ready;
        if (profile.AnesthesiaRising(patient)) return AnesthesiaAction.Wait;
        if (!canOperate && hasAnalgesic && (unconscious || shortProcedure)) return AnesthesiaAction.GiveAnalgesic;
        return hasAnesthetic ? AnesthesiaAction.GiveAnesthetic : AnesthesiaAction.Unavailable;
    }
}
