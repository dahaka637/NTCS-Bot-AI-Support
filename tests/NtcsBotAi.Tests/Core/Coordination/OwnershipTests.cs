using NtcsBotAi.Core;

namespace NtcsBotAi.Tests;

public static class OwnershipTests
{
    private static readonly AssignmentKey A = new(1, 9), B = new(2, 9);

    public static void SecondMedicCannotAcquireOwnedPatient()
    {
        var o = new Ownership();
        Check.True(o.TryAcquire(A, 0));
        Check.False(o.TryAcquire(B, 1));
        Check.Equal(1, o.OwnerOf(9));
    }

    public static void KeepAlive_RenewsProgressAndTenure()
    {
        // Espera legítima do dono (jogador olhando, anestesia agindo): não vence por "sem progresso" nem pelo teto.
        var o = new Ownership();
        o.TryAcquire(A, 0);
        for (var t = 15.0; t <= 75; t += 15) o.KeepAlive(A, t);
        Check.Equal(0, o.Expire(80, _ => true, _ => true).Count);
        Check.Equal(1, o.Expire(96, _ => true, _ => true).Count);
    }

    public static void ActiveWithoutProgress_ExpiresAfterTimeout()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        Check.Equal(0, o.Expire(19.9, _ => true, _ => true).Count);
        Check.Equal(1, o.Expire(20.1, _ => true, _ => true).Count);
    }

    public static void Suspended_ExpiresAfterAbsoluteGrace_EvenWithProgressReports()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        o.Suspend(A, 0);
        o.ReportProgress(A, "acquire:500", 5);
        Check.Equal("graça vencida", o.Expire(10.1, _ => true, _ => true)[0].Reason);
    }

    public static void RepeatedMilestone_DoesNotRenewProgress()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        o.ReportProgress(A, "acquire:500", 15);
        o.ReportProgress(A, "acquire:500", 30);
        Check.Equal("sem progresso", o.Expire(35.1, _ => true, _ => true)[0].Reason); // último marco NOVO em 15 s
    }

    public static void TenureWithoutTrigger_Expires()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        for (var i = 1; i <= 6; i++) o.ReportProgress(A, $"dist:{10 - i}", i * 10);
        Check.Equal("teto", o.Expire(60.1, _ => true, _ => true)[0].Reason); // progrediu, mas sem Triggered em 60 s
    }

    public static void SameOwnerReacquire_PreservesTenureAndMilestones()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        o.ReportProgress(A, "acquire:500", 15);
        Check.True(o.TryAcquire(A, 30));
        o.ReportProgress(A, "acquire:500", 31); // reconstrução: mesmo mandato, marco repetido
        Check.Equal("sem progresso", o.Expire(35.1, _ => true, _ => true)[0].Reason);
    }

    public static void MedicUnableToAct_ReleasedImmediately()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        Check.Equal(1, o.Expire(0.1, _ => false, _ => true).Count);
    }

    public static void NotNeeded_Released()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        Check.Equal(1, o.Expire(0.1, _ => true, _ => false).Count);
    }

    public static void Expire_ReportsHighestPrecedenceReason()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        Check.Equal("incapaz", o.Expire(25, _ => false, _ => false)[0].Reason); // incapaz e sem progresso ao mesmo tempo
    }

    public static void Triggered_RenewsTenure()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        o.ReportTriggered(A, 50);
        Check.Equal(0, o.Expire(60.1, _ => true, _ => true).Count);
    }

    public static void Mandates_ListActiveAndSuspended()
    {
        var o = new Ownership();
        o.TryAcquire(A, 0);
        o.Suspend(A, 1);
        Check.Equal("AssignmentKey { MedicId = 1, PatientId = 9 }:True", string.Join(",", o.Mandates.Select(m => $"{m.Key}:{m.Suspended}")));
    }
}
