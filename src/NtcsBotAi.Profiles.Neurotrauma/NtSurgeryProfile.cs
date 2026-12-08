using NtcsBotAi.Core;

namespace NtcsBotAi.Profiles.Neurotrauma;

/// <summary>Fatos da cirurgia no NT CS 2.0.15 (pesquisa/04 §2 e §4).</summary>
public sealed class NtSurgeryProfile : ISurgeryProfile
{
    /// <summary><c>HF.CanPerformSurgeryOn</c>: analgesia ≥ 1 ou inconsciência ≥ 0,1.</summary>
    private const float AnalgesiaToOperate = 1;
    private const float UnconsciousnessToOperate = 0.1f;

    /// <summary>A partir disto a anestesia dá <c>safesurgery</c> (anula o choque das etapas); abaixo, só analgesia.</summary>
    private const float SafeAnesthesia = 15;

    public string KitItemId => NtIds.SurgeryKit;
    public string AnestheticItemId => NtIds.Propofol;
    public string AnalgesicItemId => NtIds.Morphine;

    public bool CanOperateOn(PatientSnapshot patient) =>
        patient.Max(NtIds.Analgesia) >= AnalgesiaToOperate || patient.Max(NtIds.Unconsciousness) >= UnconsciousnessToOperate;

    public bool AnesthesiaSafe(PatientSnapshot patient) => patient.Max(NtIds.Anesthesia) >= SafeAnesthesia;

    public bool AnesthesiaRising(PatientSnapshot patient) => patient.Max(NtIds.Anesthesia) is > 0 and < SafeAnesthesia;

    public float Shock(PatientSnapshot patient) => patient.Max(NtIds.TraumaticShock);
}
