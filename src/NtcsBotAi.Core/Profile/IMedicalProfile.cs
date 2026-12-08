namespace NtcsBotAi.Core;

/// <summary>
/// Contrato de um perfil médico (E-02): metadados do mod, pacotes de protocolos, mapeamento de tipo sanguíneo e de
/// contaminação, e a condição de parada cardíaca. O Core não conhece IDs de nenhum mod.
/// </summary>
public interface IMedicalProfile
{
    string Id { get; }
    string ContentPackageName { get; }
    string WorkshopId { get; }
    IReadOnlyList<string> SupportedVersions { get; }
    IReadOnlyList<IProtocolPack> Packs { get; }

    /// <summary>Id da condição de parada cardíaca (continuidade pós-parada).</summary>
    string ArrestConditionId { get; }

    BloodGroup? BloodGroupOfAffliction(string afflictionId);

    BloodGroup? BloodGroupOfItem(string itemId);

    bool IsContaminationTag(string tag);

    /// <summary>
    /// Inconsciente pela fisiologia do mod, mesmo que o jogo base diga o contrário (a vitalidade do paciente em parada oscila
    /// em torno de 0 sob o NT). Sem modelo, vale a leitura do jogo.
    /// </summary>
    bool Unconscious(PatientSnapshot snapshot) => !snapshot.Vitals.Conscious;

    /// <summary>Paciente suspenso pelo mod (ex.: bolsa de estase do NT): sem achados, como o morto, até sair dela.</summary>
    bool Suspended(PatientSnapshot snapshot) => false;

    /// <summary>Prognóstico sem tratamento (03 §2.6). Sem modelo, ninguém é expectante.</summary>
    Prognosis Prognose(PatientSnapshot snapshot) => Prognosis.Stable;

    /// <summary>Fatos da cirurgia do mod; <c>null</c> = o perfil não opera.</summary>
    ISurgeryProfile? Surgery => null;
}
