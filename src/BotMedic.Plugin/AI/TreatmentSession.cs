using BotMedic.Core;

namespace BotMedic;

internal enum SessionStep { Approach, Secure, Acquire, Position, Apply, Verify, Cpr, Release, Done }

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

    /// <summary>Leitura do paciente imediatamente antes da aplicação, para a evidência.</summary>
    internal PatientSnapshot? Before;

    internal double AppliedAt;

    /// <summary>Carga do aparelho (bateria) imediatamente antes da aplicação; a queda é a evidência do choque.</summary>
    internal float? ChargeBefore;

    internal double NextCprCheck;

    /// <summary>Compartimento seguro escolhido pelo passo Secure.</summary>
    internal int? SafeHullId;

    /// <summary>O passo Secure já rodou neste mandato; evita alternar Secure ↔ Acquire quando não há para onde levar.</summary>
    internal bool Secured;

    internal int CprPumps;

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
        Before = null;
        ChargeBefore = null;
        CprPumps = 0;
        Secured = false;
    }
}
