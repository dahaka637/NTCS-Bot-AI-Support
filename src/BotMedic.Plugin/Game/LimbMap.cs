using Barotrauma;
using BotMedic.Core;

namespace BotMedic;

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

    /// <summary>O membro principal do local (onde o NT põe as afflictions); para o corpo inteiro, o torso.</summary>
    internal static Limb? FindLimb(Character character, BodySite site) => character.AnimController.GetLimb(site switch
    {
        BodySite.Head => LimbType.Head,
        BodySite.LeftArm => LimbType.LeftArm,
        BodySite.RightArm => LimbType.RightArm,
        BodySite.LeftLeg => LimbType.LeftLeg,
        BodySite.RightLeg => LimbType.RightLeg,
        _ => LimbType.Torso,
    });
}
