namespace NtcsBotAi.Core;

public enum AnesthesiaAction { Ready, Wait, GiveAnalgesic, GiveAnesthetic, Close, Unavailable }

/// <summary>
/// Preparo do paciente antes de cada etapa que exige o paciente operável (desenho da cirurgia §7.4): inconsciente, com anestesia
/// segura ou, num procedimento curto, com analgesia, opera. O curto vai com analgésico (o anestésico é raro); o longo acordado só
/// com anestésico, esperando ele agir. Com o local já aberto nunca espera o anestésico: a pele afastada e o osso aberto somam
/// choque no paciente acordado; dá o analgésico, que age em segundos, ou fecha.
/// </summary>
public static class AnesthesiaPlan
{
    /// <param name="has">O item está ao alcance (consultado só quando a decisão depende dele).</param>
    public static AnesthesiaAction Decide(ISurgeryProfile profile, PatientSnapshot patient, bool unconscious, bool shortProcedure, bool siteOpen,
        Func<string, bool> has, bool medicating = false)
    {
        var canOperate = profile.CanOperateOn(patient);
        if (canOperate && (unconscious || shortProcedure || profile.AnesthesiaSafe(patient))) return AnesthesiaAction.Ready;
        // Droga recém-dada ainda chegando (a morfina leva 20 s): espera o efeito, sem nova dose nem troca de droga.
        if (medicating) return AnesthesiaAction.Wait;
        var analgesicHelps = !canOperate && (unconscious || shortProcedure);
        if (siteOpen)
            return analgesicHelps && has(profile.AnalgesicItemId) ? AnesthesiaAction.GiveAnalgesic : AnesthesiaAction.Close;
        if (profile.AnesthesiaRising(patient)) return AnesthesiaAction.Wait;
        if (analgesicHelps && has(profile.AnalgesicItemId)) return AnesthesiaAction.GiveAnalgesic;
        return has(profile.AnestheticItemId) ? AnesthesiaAction.GiveAnesthetic : AnesthesiaAction.Unavailable;
    }
}
