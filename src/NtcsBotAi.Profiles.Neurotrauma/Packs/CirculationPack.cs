using NtcsBotAi.Core;

namespace NtcsBotAi.Profiles.Neurotrauma;

/// <summary>
/// Circulação: parada cardíaca, fibrilação, taquicardia, perda de sangue e pressão baixa (03 §5, §7–9).
/// A ressuscitação escolhe pelo tempo esperado até o retorno da circulação (ETR).
/// </summary>
public sealed class CirculationPack : IProtocolPack
{
    private const string ArrestId = NtIds.ArrestCondition;
    private const string FibrillationId = "fibrillation";

    /// <summary>Tempos fixos do 03 §5: aplicar 1 s; o choque do AED faz efeito em 3,2 s, o do desfibrilador em 2 s; cooldown de 5 s.</summary>
    private const float ApplyAndShock = 1 + 3.2f;
    private const float DefibShock = 1 + 2f;
    private const float ShockSpacing = 5;

    /// <summary>A adrenalina converte a parada em fibrilação 20; o RCP a termina em 20 ÷ f; com RCP bloqueado, 120 s (último recurso).</summary>
    private const float FibrillationAfterAdrenaline = 20;
    private const float LastResortSeconds = 120;

    private const double PostArrestWindowSeconds = 60;

    /// <summary>Acima disto, a dose anterior de adrenalina ainda age.</summary>
    private const float AdrenalineActing = 30;

    public string Id => "circulation";

    public IReadOnlyList<ConditionDef> Conditions { get; } =
    [
        // Foco: na parada o NT zera o oxigênio disponível e a pressão-alvo; ventilar, transfundir ou dar soro só agem com a circulação de volta.
        new(ArrestId, Tier.C, [BodySite.Body], [NtIds.CardiacArrest], (ctx, _) => ctx.Patient.Body(NtIds.CardiacArrest) > 0.1f ? 1 : 0) { Focus = true },
        new(FibrillationId, Tier.C, [BodySite.Body], [NtIds.Fibrillation], (ctx, _) => ctx.Patient.Body(NtIds.Fibrillation) is var f && f >= 1
            ? ctx.LastArrestAt is { } at && ctx.Patient.Time - at <= PostArrestWindowSeconds ? 0.9f : Math.Clamp(f / 40, 0.3f, 0.8f)
            : 0),
        new("increased_heart_rate", Tier.C, [BodySite.Body], [NtIds.IncreasedHeartRate],
            (ctx, _) => ctx.Patient.Body(NtIds.IncreasedHeartRate) is var v && v >= 50 ? Math.Clamp(v / 100 * 0.6f, 0.3f, 0.6f) : 0),
        new("blood_loss", Tier.C, [BodySite.Body], [NtIds.BloodLoss], (ctx, _) => ctx.Patient.Body(NtIds.BloodLoss) switch
        {
            >= 45 => 0.9f,
            >= 30 => 0.6f,
            >= 15 => 0.3f,
            _ => 0,
        }),
        // Leitura ausente vale 0: a pressão só conta se a leitura existir.
        new("low_pressure", Tier.C, [BodySite.Body], [NtIds.BloodPressure, NtIds.BloodLoss], (ctx, _) =>
            // Também com perda de sangue alta: a transfusão (blood_loss, faixa mais alta) vem antes; sem sangue compatível, o soro
            // segura a pressão (no NT, pressão < 70 alimenta a hipoxemia).
            ctx.Patient.SitesWith(NtIds.BloodPressure).Any() && ctx.Patient.Body(NtIds.BloodPressure) < 70 ? 0.5f : 0),
    ];

    public IReadOnlyList<InterventionDef> Interventions { get; } =
    [
        new()
        {
            Id = "adrenaline", Treats = [ArrestId], ItemIds = [NtIds.Adrenaline],
            Formula = SkillFormula.None, RequiredSkill = 0, Benefit = 1, FailureHarm = 0, ApplySeconds = 1, RedoseSeconds = 60,
            RequiredAfflictionIds = [NtIds.AfAdrenaline], UsesProfileHandler = true,
            Blocker = ctx => ctx.Patient.Body(NtIds.AfAdrenaline) > AdrenalineActing ? "adrenalina ainda agindo" : null,
            Etr = AdrenalineEtr,
            Evidence = e => e.After.Body(NtIds.AfAdrenaline) > e.Before.Body(NtIds.AfAdrenaline) ? ExecutionSignal.Triggered : ExecutionSignal.None,
        },
        new()
        {
            Id = "aed", Treats = [ArrestId, FibrillationId, "increased_heart_rate"], ItemIds = [NtIds.Aed], ReusableItem = true,
            Formula = SkillFormula.None, RequiredSkill = 0, Benefit = 1, FailureHarm = 0, ApplySeconds = 1,
            // Bateria gasta: troca por uma do submarino antes do choque.
            RequiredContent = new Dictionary<string, string[]> { [NtIds.Aed] = NtIds.Batteries },
            RequiredAfflictionIds = [], UsesProfileHandler = true,
            Etr = AedEtr,
            Evidence = BatteryDropped,
        },
        new()
        {
            Id = "defibrillator", Treats = [ArrestId, FibrillationId], ItemIds = [NtIds.Defibrillator], ReusableItem = true,
            Formula = SkillFormula.None, RequiredSkill = 0, Benefit = 1, FailureHarm = 0, ApplySeconds = 1,
            RequiredContent = new Dictionary<string, string[]> { [NtIds.Defibrillator] = NtIds.Batteries },
            RequiredAfflictionIds = [], UsesProfileHandler = true,
            Etr = DefibrillatorEtr,
            Evidence = BatteryDropped,
        },
        new()
        {
            // Mecânica do jogo, sem item; a evidência vem do hook de sucesso do RCP no plugin.
            Id = "cpr", Treats = [ArrestId, FibrillationId], ItemIds = [],
            Formula = SkillFormula.None, RequiredSkill = 0, Benefit = 1, FailureHarm = 0, ApplySeconds = 0,
            RequiredAfflictionIds = [NtIds.CardiacArrest, NtIds.Fibrillation],
            Blocker = ctx => CprBlocked(ctx.Patient, ctx.Medic),
            Etr = CprEtr,
            Evidence = _ => ExecutionSignal.None,
        },
        new()
        {
            Id = "transfusion", Treats = ["blood_loss"], ItemIds = NtIds.BloodPacks,
            Formula = SkillFormula.None, RequiredSkill = 0, Benefit = 0.7f, FailureHarm = 0, ApplySeconds = 2, RedoseSeconds = 3,
            RequiredAfflictionIds = [NtIds.BloodLoss], UsesProfileHandler = true,
            Blocker = ctx => ctx.Item?.DonorGroup is not { } donor ? null
                : ctx.Patient.BloodGroup is { } recipient ? (Blood.CanReceive(recipient, donor) ? null : "sangue incompatível")
                : donor == BloodGroup.ONeg ? null : "tipo do paciente desconhecido: só O−",
            Evidence = e => e.ItemConsumed || e.Before.Body(NtIds.BloodLoss) - e.After.Body(NtIds.BloodLoss) >= 15 ? ExecutionSignal.Triggered : ExecutionSignal.None,
        },
        Fluid("saline", NtIds.AntiBloodLoss1, requiredSkill: 10, NtIds.Acidosis, NtIds.AfSaline, "acidose alta"),
        Fluid("ringer", NtIds.RingersSolution, requiredSkill: 20, NtIds.Alkalosis, NtIds.AfRingers, "alcalose alta"),
    ];

    private static InterventionDef Fluid(string id, string item, float requiredSkill, string imbalance, string marker, string blocked) => new()
    {
        Id = id, Treats = ["low_pressure"], ItemIds = [item],
        Formula = SkillFormula.Linear, RequiredSkill = requiredSkill, Benefit = 0.4f, FailureHarm = 0,
        ApplySeconds = 2, DeliverySeconds = 10, RedoseSeconds = 15, NeedsModProcessing = true,
        RequiredAfflictionIds = [imbalance, marker], UsesProfileHandler = true,
        Blocker = ctx => ctx.Patient.Body(imbalance) > 20 ? blocked : null,
        Evidence = e => e.After.Body(marker) > e.Before.Body(marker) ? ExecutionSignal.Triggered : ExecutionSignal.None,
    };

    private static ExecutionSignal BatteryDropped(EvidenceInput e) => e.BatteryDrop > 0 ? ExecutionSignal.Triggered : ExecutionSignal.None;

    private static bool IsArrest(EtrContext ctx) => ctx.Finding.ConditionId == ArrestId;

    /// <summary>Chance de um choque do AED reverter a parada: clamp(skill/200; 0,2; 0,4).</summary>
    private static float AedArrestChance(MedicProfile medic) => Math.Clamp(medic.MedicalSkill / 200, 0.2f, 0.4f);

    private static float? AedEtr(EtrContext ctx)
    {
        var t = ctx.Item?.SecondsToHand ?? 0;
        if (ctx.Item?.Charges == 0) return null;
        if (!IsArrest(ctx)) return t + ApplyAndShock; // na fibrilação o choque é determinístico
        var p = AedArrestChance(ctx.Medic);
        // Na parada, com poucas cargas e uma adrenalina que dê para usar agora, o caminho adrenalina → AED é melhor.
        if (ctx.Item?.Charges is { } charges && 1 - MathF.Pow(1 - p, charges) < 0.5f && AdrenalineUsable(ctx)) return null;
        return t + ApplyAndShock + (1 / p - 1) * ShockSpacing;
    }

    private static float? AdrenalineEtr(EtrContext ctx)
    {
        var t = ctx.Item?.SecondsToHand ?? 0;
        var aed = ctx.AllItems.Where(i => i.ItemId == NtIds.Aed && i.Ready && i.Charges != 0).Select(i => (float?)i.SecondsToHand).Min();
        if (aed is { } aedToHand) return t + 1 + aedToHand + ApplyAndShock;
        return CprBlocked(ctx.Patient, ctx.Medic) is not null ? t + 1 + LastResortSeconds : t + 1 + FibrillationAfterAdrenaline / CprEffectiveness(ctx.Medic);
    }

    private static float? DefibrillatorEtr(EtrContext ctx)
    {
        if (ctx.Item?.Charges == 0) return null;
        var skill = ctx.Medic.MedicalSkill / 100;
        var p = IsArrest(ctx) ? MathF.Pow(skill, 4) : skill * skill;
        if (p <= 0) return null;
        return (ctx.Item?.SecondsToHand ?? 0) + DefibShock + (1 / Math.Min(p, 1) - 1) * ShockSpacing;
    }

    /// <summary>
    /// Motivo para não fazer RCP, ou <c>null</c>. Na parada, nunca a consciência: o NT a tira em segundos, e largar o paciente nesse
    /// intervalo deixava o médico parado ao lado. Fora dela, só o paciente acordado além da tolerância (a consciência oscila na
    /// fibrilação, e o RCP do jogo só age em quem está incapacitado).
    /// </summary>
    private static string? CprBlocked(PatientSnapshot patient, MedicProfile medic) =>
        medic.SimplePhysics ? "socorrista em simple physics (sem animação de RCP)"
        : patient.Body(NtIds.CardiacArrest) <= 0.1f && patient.Vitals.Conscious && !patient.Vitals.RecentlyIncapacitated ? "paciente consciente"
        : null;

    /// <summary>Adrenalina entre os itens, sem outra dose ainda agindo e fora da janela de nova dose.</summary>
    private static bool AdrenalineUsable(EtrContext ctx) =>
        ctx.AllItems.Any(i => i.ItemId == NtIds.Adrenaline) && ctx.Patient.Body(NtIds.AfAdrenaline) <= AdrenalineActing
        && ctx.LockedOut?.Invoke("adrenaline") != true;

    private static float? CprEtr(EtrContext ctx)
    {
        var f = CprEffectiveness(ctx.Medic);
        return IsArrest(ctx)
            ? (ctx.Patient.Body(NtIds.CardiacArrest) - 5) / (2 * f) + FibrillationAfterAdrenaline / f
            : ctx.Patient.Body(NtIds.Fibrillation) / f;
    }

    /// <summary>
    /// Fração do tempo com o buff de RCP ativo: 1 − (1 − P_bomba)⁴, com P_bomba = clamp((0,007 × skill)²; 0,05; 0,5)
    /// (uma bomba por segundo; o buff dura 4 s).
    /// </summary>
    private static float CprEffectiveness(MedicProfile medic)
    {
        var pump = Math.Clamp(MathF.Pow(0.007f * medic.MedicalSkill, 2), 0.05f, 0.5f);
        return 1 - MathF.Pow(1 - pump, 4);
    }
}
