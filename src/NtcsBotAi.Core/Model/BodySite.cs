namespace NtcsBotAi.Core;

/// <summary>Local do corpo de uma leitura ou intervenção. <see cref="Body"/> é o corpo inteiro, não um membro.</summary>
public enum BodySite { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg, Body }

public static class BodySiteExtensions
{
    /// <summary>Braços e pernas: onde cabe torniquete.</summary>
    public static bool IsExtremity(this BodySite site) => site is BodySite.LeftArm or BodySite.RightArm or BodySite.LeftLeg or BodySite.RightLeg;

    /// <summary>Qualquer membro físico (tudo menos o corpo inteiro).</summary>
    public static bool IsLimb(this BodySite site) => site != BodySite.Body;
}
