namespace NtcsBotAi.Core;

/// <summary>Como a habilidade médica vira chance de sucesso (03 §2).</summary>
public enum SkillFormula { Linear, VanillaXml, None }

public static class SkillMath
{
    /// <summary>clamp(skill/req; 0; 1); requisito ≤ 0 → 1.</summary>
    public static float Linear(float skill, float req) => req <= 0 ? 1 : Math.Clamp(skill / req, 0, 1);

    /// <summary>Fórmula do jogo base para itens só de XML: min(1; clamp((skill − req + 100)/100; 0; 1) / 0,5).</summary>
    public static float VanillaXml(float skill, float req) => Math.Min(1, Math.Clamp((skill - req + 100) / 100, 0, 1) / 0.5f);

    /// <summary>
    /// Chance de sucesso. Para <see cref="SkillFormula.Linear"/>, a configuração de checagem do jogo base no mod decide:
    /// ligada → fórmula do jogo base; desligada → linear; desconhecida → o mínimo das duas.
    /// </summary>
    public static float Success(SkillFormula formula, float skill, float req, bool? vanillaSkillCheck) => formula switch
    {
        SkillFormula.Linear => vanillaSkillCheck switch
        {
            true => VanillaXml(skill, req),
            false => Linear(skill, req),
            null => Math.Min(Linear(skill, req), VanillaXml(skill, req)),
        },
        SkillFormula.VanillaXml => VanillaXml(skill, req),
        _ => 1,
    };
}
