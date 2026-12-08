namespace NtcsBotAi.Core;

/// <summary>
/// Eixo de execução de uma tentativa (ADR-0007): registrada antes de aplicar; confirmada pela evidência;
/// falha observada; ou incerta (sem evidência dentro do prazo).
/// </summary>
public enum ExecutionState { Recorded, Triggered, ExecutionFailed, Uncertain }

/// <summary>Uma aplicação de intervenção num paciente. Tempo em segundos de jogo.</summary>
public sealed class Attempt
{
    public required long Id { get; init; }
    public required int PatientId { get; init; }
    public required int MedicId { get; init; }
    public required string InterventionId { get; init; }
    public required BodySite Site { get; init; }

    /// <summary>Entrega ao longo do tempo (ex.: soro); 0 = instantânea.</summary>
    public required float DeliverySeconds { get; init; }

    /// <summary>Intervalo de atualização do mod médico; a entrega só termina depois de mais um ciclo dele.</summary>
    public required float UpdateIntervalSeconds { get; init; }

    public required double RecordedAt { get; init; }
    public ExecutionState State { get; internal set; } = ExecutionState.Recorded;
    public double? TriggeredAt { get; internal set; }
    public double DeliveryEndsAt { get; internal set; }
}
