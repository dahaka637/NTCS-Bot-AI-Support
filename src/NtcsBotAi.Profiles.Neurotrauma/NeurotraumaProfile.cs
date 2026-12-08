using NtcsBotAi.Core;

namespace NtcsBotAi.Profiles.Neurotrauma;

/// <summary>Perfil do Neurotrauma CS 2.0.15: pacotes de protocolos, tipos sanguíneos e contaminação.</summary>
public sealed class NeurotraumaProfile : IMedicalProfile
{
    private static readonly Dictionary<string, BloodGroup> GroupByName = new()
    {
        ["o_negative"] = BloodGroup.ONeg, ["o_positive"] = BloodGroup.OPos,
        ["a_negative"] = BloodGroup.ANeg, ["a_positive"] = BloodGroup.APos,
        ["b_negative"] = BloodGroup.BNeg, ["b_positive"] = BloodGroup.BPos,
        ["ab_negative"] = BloodGroup.ABNeg, ["ab_positive"] = BloodGroup.ABPos,
    };

    public string Id => "neurotrauma";
    public string ContentPackageName => "Neurotrauma CS";
    public string WorkshopId => "3744761298";
    public IReadOnlyList<string> SupportedVersions { get; } = ["2.0.15"];
    public IReadOnlyList<IProtocolPack> Packs { get; } = [new HemorrhagePack(), new CirculationPack(), new AirwayPack(), new OperationalPack(), new MaintenancePack(), new ToxicologyPack(), new SurgeryPack()];
    public string ArrestConditionId => NtIds.ArrestCondition;

    public ISurgeryProfile Surgery { get; } = new NtSurgeryProfile();

    /// <summary>O tipo sanguíneo é uma affliction oculta com o nome do grupo (ex.: <c>o_negative</c>).</summary>
    public BloodGroup? BloodGroupOfAffliction(string afflictionId) => GroupByName.TryGetValue(afflictionId, out var group) ? group : null;

    /// <summary><c>antibloodloss2</c> é O−; as demais bolsas seguem <c>bloodpack{grupo}_{rh}</c>.</summary>
    public BloodGroup? BloodGroupOfItem(string itemId) =>
        itemId == NtIds.AntiBloodLoss2 ? BloodGroup.ONeg
        : itemId.StartsWith(NtIds.BloodPackPrefix, StringComparison.Ordinal) ? BloodGroupOfAffliction(itemId[NtIds.BloodPackPrefix.Length..])
        : null;

    /// <summary>Dano neurológico em que o NT mata (pesquisa/02).</summary>
    private const float BrainDeath = 200;

    /// <summary>Abaixo disto o dano neurológico praticamente não sobe: sem relógio de morte.</summary>
    private const float MinNeuroRate = 0.05f;

    /// <summary>Hipoxemia a partir da qual reverter a causa conta como trabalho de volume (sangue, soro).</summary>
    private const float HypoxemiaForVolume = 50;

    /// <summary>Reverter uma parada cardíaca: RCP, adrenalina e desfibrilador com 20 a 40% por choque (5 s entre choques).</summary>
    private const float ArrestReversalSeconds = 40;

    /// <summary>Reverter uma parada respiratória: ventilar com o Ambu.</summary>
    private const float ApneaReversalSeconds = 10;

    /// <summary>Reverter hipoxemia por pouco volume ou pressão: sangue ou soro.</summary>
    private const float VolumeReversalSeconds = 20;

    /// <summary>
    /// Prognóstico sem tratamento (03 §2.6). O NT mata pelo dano neurológico (200), que sobe hipoxemia/100 + choque/100 por
    /// segundo (pesquisa/02, AD:1643); com o coração ou a respiração parados, a hipoxemia vai a 100. O tempo para reverter
    /// é o da causa mais demorada presente.
    /// </summary>
    public Prognosis Prognose(PatientSnapshot snapshot)
    {
        var arrest = snapshot.Max(NtIds.CardiacArrest) > 0.1f;
        var apnea = snapshot.Max(NtIds.RespiratoryArrest) > 0.1f;
        var hypoxemia = arrest || apnea ? 100 : snapshot.Max(NtIds.Hypoxemia);
        var rate = hypoxemia / 100 + snapshot.Max(NtIds.TraumaticShock) / 100;
        var seconds = rate < MinNeuroRate ? float.PositiveInfinity : Math.Max(0, BrainDeath - snapshot.Max(NtIds.Neurotrauma)) / rate;
        var reversal = arrest ? ArrestReversalSeconds : apnea ? ApneaReversalSeconds : hypoxemia >= HypoxemiaForVolume ? VolumeReversalSeconds : 0;
        return new Prognosis(seconds, reversal);
    }

    /// <summary>
    /// Inconsciente pelo NT (pesquisa/02): parada cardíaca, dano neurológico &gt; 100, hipoxemia &gt; 80 ou overdose de opioide &gt; 60;
    /// ou desacordado pelo jogo base.
    /// </summary>
    public bool Unconscious(PatientSnapshot snapshot) =>
        !snapshot.Vitals.Conscious || snapshot.Max(NtIds.CardiacArrest) > 0.1f || snapshot.Max(NtIds.Neurotrauma) > 100
        || snapshot.Max(NtIds.Hypoxemia) > 80 || snapshot.Max(NtIds.OpiateOverdose) > 60;

    /// <summary>Na bolsa de estase o NT congela quase toda a progressão e força a parada a cada ciclo: não há o que tratar até sair dela.</summary>
    public bool Suspended(PatientSnapshot snapshot) => snapshot.Max(NtIds.Stasis) > 0;

    public bool IsContaminationTag(string tag) =>
        tag == "sepsis" || tag.StartsWith("acid:", StringComparison.Ordinal) || tag.StartsWith("alkal:", StringComparison.Ordinal);
}
