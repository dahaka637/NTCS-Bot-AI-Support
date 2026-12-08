using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// Cirurgia em andamento numa sessão (desenho da cirurgia §7.4). O andamento clínico vem do paciente (<see cref="ProcedurePlanner"/>):
/// aqui fica só o que ele não mostra — a última ação à espera do efeito, as falhas, o fechamento e a pausa.
/// </summary>
internal sealed class SurgeryState(string procedureId, BodySite site, bool needsPropofol, bool needsAnalgesia)
{
    internal string ProcedureId { get; } = procedureId;
    internal BodySite Site { get; } = site;

    /// <summary>Preparo de anestesia previsto na escolha: o que levar na viagem de preparo.</summary>
    internal bool NeedsPropofol { get; } = needsPropofol;
    internal bool NeedsAnalgesia { get; } = needsAnalgesia;

    /// <summary>Kit e consumíveis já com o cirurgião (uma viagem antes de abrir).</summary>
    internal bool Prepared;

    /// <summary>Item que o cirurgião está indo buscar: o mesmo alvo até pegar.</summary>
    internal int? FetchTarget;

    /// <summary>Alguma ação já foi feita nesta cirurgia (para as falas).</summary>
    internal bool Acted;

    /// <summary>Etapa da última ação e quando foi: o efeito é conferido no paciente.</summary>
    internal string? PendingStep;
    internal double ActedAt;

    /// <summary>Medida da etapa repetida antes da última ação (a serra soma a cada uso).</summary>
    internal float PendingProgress;

    /// <summary>Falhas seguidas na mesma etapa.</summary>
    internal string? FailedStep;
    internal int Failures;

    /// <summary>Só fechar (sutura) e encerrar: falhas demais, choque alto, falta de material ou de anestesia.</summary>
    internal string? Closing;

    /// <summary>O local esteve aberto nesta cirurgia: fechado de novo com a indicação ainda presente, o mod não curou.</summary>
    internal bool WasOpen;

    /// <summary>Etapas presentes quando um jogador selecionou o paciente: se mudarem, ele assumiu.</summary>
    internal HashSet<(string Id, BodySite Site)>? PausedStages;

    /// <summary>Quando conferir de novo os primeiros socorros (ameaça imediata no meio da cirurgia).</summary>
    internal double NextFirstAidCheck;

    /// <summary>Quando o anestésico ou analgésico foi aplicado por último.</summary>
    internal double MedicatedAt = double.NegativeInfinity;

    /// <summary>Desde quando espera a anestesia subir até o seguro (o propofol leva ~47 s no NT).</summary>
    internal double? AnesthesiaWaitSince;
}
