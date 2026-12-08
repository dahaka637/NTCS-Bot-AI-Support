namespace NtcsBotAi.Core;

/// <summary>
/// O que a cirurgia precisa saber do mod (desenho da cirurgia §7.4): o kit, o anestésico e o analgésico, quando o mod deixa
/// operar, quando a anestesia já anula o choque das etapas e o choque traumático atual.
/// </summary>
public interface ISurgeryProfile
{
    string KitItemId { get; }

    /// <summary>Anestesia geral: anula o choque das etapas depois de agir.</summary>
    string AnestheticItemId { get; }

    /// <summary>Basta para o mod deixar operar um paciente acordado.</summary>
    string AnalgesicItemId { get; }

    bool CanOperateOn(PatientSnapshot patient);

    bool AnesthesiaSafe(PatientSnapshot patient);

    /// <summary>Anestésico já agindo, ainda abaixo do seguro: esperar em vez de aplicar outro.</summary>
    bool AnesthesiaRising(PatientSnapshot patient);

    float Shock(PatientSnapshot patient);
}
