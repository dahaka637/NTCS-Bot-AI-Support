using NtcsBotAi.Core;

namespace NtcsBotAi;

internal enum SessionStep { Approach, Secure, Acquire, Position, Apply, Verify, Cpr, Surgery, Release, Done }

internal enum OutcomeKind { Completed, Failed, Cancelled, Suspended }

internal readonly record struct SessionOutcome(OutcomeKind Kind, string Reason);

/// <summary>
/// Estado de um atendimento (médico × paciente). Sobrevive à reconstrução do objetivo pelo jogo;
/// a geração dá a autoridade: só a instância atual mexe na sessão (02 §6.1).
/// </summary>
internal sealed class TreatmentSession(AssignmentKey key)
{
    internal AssignmentKey Key { get; } = key;
    internal int Generation;
    internal SessionStep Step = SessionStep.Approach;
    internal double StepStartedAt;

    /// <summary>Menor faixa de distância (100 unidades) já alcançada neste mandato.</summary>
    internal int DistanceBucket = int.MaxValue;

    internal SessionOutcome? Outcome;

    /// <summary>Tratamento escolhido em andamento (intervenção, local e item).</summary>
    internal Candidate? Current;

    internal double? ApplyStartedAt;
    internal long? AttemptId;

    internal double AppliedAt;

    internal double NextCprCheck;

    /// <summary>Compartimento seguro escolhido pelo passo Secure.</summary>
    internal int? SafeHullId;

    /// <summary>Destinos do arrasto sem caminho nesta passagem pelo Secure: o próximo seguro é tentado no lugar deles.</summary>
    internal readonly HashSet<int> UnreachableHulls = [];

    /// <summary>O passo Secure já rodou neste mandato; evita alternar Secure ↔ Acquire quando não há para onde levar.</summary>
    internal bool Secured;

    /// <summary>Depois de assegurar, a partir de quando conferir de novo o local.</summary>
    internal double SecureRetryAt;

    /// <summary>O médico saiu para buscar um tanque de oxigênio para o traje do paciente.</summary>
    internal bool FetchingTank;

    /// <summary>Sem tanque no submarino: só volta a cuidar do traje depois disto.</summary>
    internal double SuitRetryAt;

    /// <summary>Esperando uma opção melhor sair da janela de nova dose: só seleciona de novo a partir daqui.</summary>
    internal double NextSelectAt;

    internal bool Waiting;

    /// <summary>Início da espera curta atual (teto em <c>AcquireStep.MaxWaitSeconds</c>).</summary>
    internal double WaitingSince;

    internal int CprPumps;

    /// <summary>Cirurgia em andamento; sobrevive às idas aos primeiros socorros no meio (a trava continua).</summary>
    internal SurgeryState? Surgery;

    /// <summary>Recomeça para um novo mandato, depois que o anterior terminou.</summary>
    internal void Restart()
    {
        Step = SessionStep.Approach;
        StepStartedAt = 0;
        DistanceBucket = int.MaxValue;
        Outcome = null;
        Current = null;
        ApplyStartedAt = null;
        AttemptId = null;
        CprPumps = 0;
        Surgery = null;
        Secured = false;
        SecureRetryAt = 0;
        FetchingTank = false;
        SuitRetryAt = 0;
        NextSelectAt = 0;
        Waiting = false;
    }
}
