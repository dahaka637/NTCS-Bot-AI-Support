namespace NtcsBotAi.Core;

/// <summary>O que a evidência diz de uma aplicação: nada ainda, efeito confirmado, ou falha observada.</summary>
public enum ExecutionSignal { None, Triggered, Failed }

/// <summary>Leituras antes e depois da aplicação, no local tratado, para a evidência da intervenção.</summary>
public readonly record struct EvidenceInput(PatientSnapshot Before, PatientSnapshot After, BodySite Site, bool ItemConsumed, float BatteryDrop);
