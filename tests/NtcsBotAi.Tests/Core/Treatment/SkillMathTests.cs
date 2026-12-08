using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class SkillMathTests
{
    public static void Linear_HalfSkill_IsHalf() => Check.Near(0.5f, SkillMath.Linear(15, 30));

    public static void VanillaXml_RollMakesMidSkillCertain()
    {
        Check.Near(1f, SkillMath.VanillaXml(55, 55));
        Check.Near(0.9f, SkillMath.VanillaXml(0, 55));
    }

    public static void UnknownNtFormula_TakesMinimum() =>
        Check.Near(Math.Min(SkillMath.Linear(15, 30), SkillMath.VanillaXml(15, 30)), SkillMath.Success(SkillFormula.Linear, 15, 30, null));

    public static void KnownVanillaCheck_UsesVanillaFormula() =>
        Check.Near(SkillMath.VanillaXml(15, 30), SkillMath.Success(SkillFormula.Linear, 15, 30, true));
}
