using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Converte entre membros do jogo e locais do corpo do Core.</summary>
internal static class LimbMap
{
    /// <summary>Mãos e antebraços contam como o braço; coxas e pés, como a perna; mandíbula, como a cabeça.</summary>
    internal static BodySite ToSite(LimbType type) => type switch
    {
        LimbType.Head or LimbType.Jaw => BodySite.Head,
        LimbType.LeftArm or LimbType.LeftForearm or LimbType.LeftHand => BodySite.LeftArm,
        LimbType.RightArm or LimbType.RightForearm or LimbType.RightHand => BodySite.RightArm,
        LimbType.LeftLeg or LimbType.LeftThigh or LimbType.LeftFoot => BodySite.LeftLeg,
        LimbType.RightLeg or LimbType.RightThigh or LimbType.RightFoot => BodySite.RightLeg,
        _ => BodySite.Torso,
    };

    /// <summary>
    /// O membro que a interface de saúde do jogo passa ao tratar o local: o primeiro da mesma região de saúde, decepado ou não
    /// (a coxa, na perna); para o corpo inteiro, o torso. O <c>GetLimb</c> do jogo pula membro decepado, e a explosão arranca a perna
    /// abaixo do joelho: o bot passava nulo e o handler do NT falhava sem aplicar nada.
    /// </summary>
    internal static Limb? FindLimb(Character character, BodySite site)
    {
        var ragdoll = character.AnimController;
        var region = ragdoll.GetLimb(site switch
        {
            BodySite.Head => LimbType.Head,
            BodySite.LeftArm => LimbType.LeftArm,
            BodySite.RightArm => LimbType.RightArm,
            BodySite.LeftLeg => LimbType.LeftLeg,
            BodySite.RightLeg => LimbType.RightLeg,
            _ => LimbType.Torso,
        }, excludeSevered: false);
        return region is null ? null : ragdoll.Limbs.FirstOrDefault(l => l.HealthIndex == region.HealthIndex);
    }
}
