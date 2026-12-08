namespace NtcsBotAi;

/// <summary>
/// O que se sabe do mod médico em tempo de execução, só por leitura (02 §6.2). Cada perfil tem a sua sonda.
/// Quando a leitura não é confiável, a sonda fica em modo heurístico e o seletor trabalha em modo restrito.
/// </summary>
internal interface IMedicalRuntimeProbe
{
    /// <summary><see cref="ProbeModes.Reflection"/> ou <see cref="ProbeModes.Heuristic"/>.</summary>
    string Mode { get; }

    /// <summary>Verdadeiro só em reflexão e com o processamento fisiológico do mod confirmado como ligado.</summary>
    bool ProcessingKnown { get; }

    /// <summary>Configuração de checagem de skill do jogo base no mod; <c>null</c> quando desconhecida.</summary>
    bool? VanillaSkillCheck { get; }

    /// <summary>Intervalo de atualização do mod em segundos; o padrão do mod quando não dá para ler.</summary>
    float UpdateIntervalSeconds { get; }

    /// <summary>Linhas para o <c>ntcsbotai status</c>.</summary>
    IReadOnlyList<string> DiagnosticLines();

    /// <summary>Em modo heurístico, procura o mod de novo: ele pode ter carregado depois do plugin.</summary>
    void RetryIfHeuristic();
}

/// <summary>Valores de <see cref="IMedicalRuntimeProbe.Mode"/>.</summary>
internal static class ProbeModes
{
    internal const string Reflection = "reflexão";
    internal const string Heuristic = "heurística";
}
