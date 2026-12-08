using BotMedic.Core;

namespace BotMedic.Profiles.Neurotrauma;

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
    public IReadOnlyList<IProtocolPack> Packs { get; } = [new HemorrhagePack(), new CirculationPack(), new AirwayPack(), new OperationalPack(), new MaintenancePack()];
    public string ArrestConditionId => NtIds.ArrestCondition;

    /// <summary>O tipo sanguíneo é uma affliction oculta com o nome do grupo (ex.: <c>o_negative</c>).</summary>
    public BloodGroup? BloodGroupOfAffliction(string afflictionId) => GroupByName.TryGetValue(afflictionId, out var group) ? group : null;

    /// <summary><c>antibloodloss2</c> é O−; as demais bolsas seguem <c>bloodpack{grupo}_{rh}</c>.</summary>
    public BloodGroup? BloodGroupOfItem(string itemId) =>
        itemId == NtIds.AntiBloodLoss2 ? BloodGroup.ONeg
        : itemId.StartsWith(NtIds.BloodPackPrefix, StringComparison.Ordinal) ? BloodGroupOfAffliction(itemId[NtIds.BloodPackPrefix.Length..])
        : null;

    public bool IsContaminationTag(string tag) =>
        tag == "sepsis" || tag.StartsWith("acid:", StringComparison.Ordinal) || tag.StartsWith("alkal:", StringComparison.Ordinal);
}
