using Barotrauma;
using Microsoft.Xna.Framework;

namespace NtcsBotAi.Smoke;

/// <summary>
/// Modo lastro (NTCSBOTAI_SMOKE=lastro): um tripulante desmaia (parada cardíaca) dentro de um tanque de lastro, que o harness
/// mantém com água pela metade. Os bots ficam em física simplificada (sem jogadores no servidor), e ninguém recebe traje:
/// o médico precisa buscar equipamento, ligar a física completa e arrastar o paciente para um compartimento seco.
/// </summary>
public sealed partial class SmokePlugin
{
    private const double BallastSeconds = 150;
    private const float BallastWater = 0.6f;

    private static readonly bool BallastMode = Environment.GetEnvironmentVariable("NTCSBOTAI_SMOKE") == "lastro";

    private Character? ballastPatient;
    private Hull? ballastHull;
    private double ballastAt = -1;
    private double ballastFaintedAt = -1;
    private double nextBallastReport;
    private readonly HashSet<string> seenBallastTrace = [];

    private void StartBallast(double now)
    {
        ballastPatient = Crew().FirstOrDefault();
        ballastHull = Hull.HullList.Where(h => h.Submarine == Submarine.MainSub && h.IsWetRoom && h.Rect.Height >= 100)
            .MaxBy(h => h.Volume);
        if (ballastPatient is null || ballastHull is null)
        {
            Say($"lastro: INCONCLUSIVO, paciente {ballastPatient?.Name ?? "nenhum"}, tanque {ballastHull?.DisplayName ?? "nenhum"}");
            Finish();
            return;
        }
        // Acordado, ele sairia do tanque sozinho: primeiro desmaia (parada cardíaca), depois vai para o tanque.
        Say($"lastro: {StartArrest(ballastPatient)}; médicos: {string.Join(", ", Bots().Where(IsMedic).Select(m => m.Name))}");
        ballastAt = now;
        nextBallastReport = now + 5;
    }

    private void TickBallast(double now)
    {
        if (ballastPatient is not { } patient || ballastHull is not { } hull) return;
        var t = now - ballastAt;
        // A água fica pela metade enquanto o paciente estiver lá (as bombas de lastro esvaziariam o tanque).
        if (patient.CurrentHull == hull) hull.WaterVolume = Math.Max(hull.WaterVolume, hull.Volume * BallastWater);
        if (ballastFaintedAt < 0)
        {
            if (!patient.IsIncapacitated) return;
            ballastFaintedAt = now;
            patient.TeleportTo(new Vector2(hull.WorldPosition.X, hull.WorldRect.Y - hull.Rect.Height + 60));
            hull.WaterVolume = Math.Max(hull.WaterVolume, hull.Volume * BallastWater);
            Say($"lastro: {patient.Name} desmaiou em t={t:0} s e foi para {hull.DisplayName} (água {hull.WaterPercentage:0}%)");
            return;
        }
        foreach (var bot in Character.CharacterList.Where(c => c.AIController is HumanAIController))
            foreach (var line in FullTrace(bot).Where(l => l.Contains(patient.Name)))
                if ((line.Contains("atribuído") || line.Contains("assegurar") || line.Contains("levar") || line.Contains("seguro") || line.Contains("veto")
                        || line.Contains("inalcançável") || line.Contains("passo Secure") || line.Contains("aplicou")) && seenBallastTrace.Add($"{bot.ID}|{line}"))
                    Say($"lastro: [{bot.Name}] {line}");
        if (now >= nextBallastReport)
        {
            nextBallastReport = now + 10;
            var medic = Bots().Where(IsMedic).MinBy(m => Vector2.Distance(m.WorldPosition, patient.WorldPosition));
            Say($"lastro: t={t:0} s: {patient.Name} {(patient.IsDead ? "MORTO" : "vivo")}, em {patient.CurrentHull?.DisplayName} (água {patient.CurrentHull?.WaterPercentage:0}%, lastro {patient.CurrentHull?.IsWetRoom}), cabeça na água {patient.AnimController.HeadInWater}"
                + (medic is null ? "" : $"; médico {medic.Name} a {Vector2.Distance(medic.WorldPosition, patient.WorldPosition) / 100:0} m, traje {HumanAIController.HasDivingSuit(medic) || HumanAIController.HasDivingMask(medic)}, física simplificada {medic.AnimController.SimplePhysicsEnabled}, segurando {medic.SelectedCharacter?.Name ?? "ninguém"}"));
        }
        var outside = patient.CurrentHull is { IsWetRoom: false, WaterPercentage: < 10 };
        if (now - ballastFaintedAt >= BallastSeconds || patient.IsDead || outside && now - ballastFaintedAt > 5)
        {
            Say($"lastro: FIM em t={t:0} s: {patient.Name} {(patient.IsDead ? "MORTO" : "vivo")}, em {patient.CurrentHull?.DisplayName}, fora do lastro e seco: {outside}");
            Finish();
        }
    }
}
