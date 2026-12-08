using NtcsBotAi.Core;
using static NtcsBotAi.Tests.Fx;

namespace NtcsBotAi.Tests;

public static class ResuscitationTests
{
    private static PatientSnapshot Arrest() => Snap.Patient().WithBody("cardiacarrest", 100).Unconscious().At();

    public static void AedInHand_BeatsFetchingAdrenaline() =>
        Check.Equal("aed", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed"), Fx.InWorld("adrenaline", 20)).Chosen!.Intervention.Id);

    public static void AdrenalineAndAedInHand_ChoosesAdrenalineFirst() =>
        Check.Equal("adrenaline", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed"), Fx.InHand("adrenaline")).Chosen!.Intervention.Id);

    public static void AfterAdrenaline_FibrillationKeepsPostArrestThreat()
    {
        var a = Assessor.Assess(Snap.Patient().WithBody("fibrillation", 20).At(30), Fx.Nt.Conditions, lastArrestAt: 0);
        Check.True(a.Findings.First(f => f.ConditionId == "fibrillation").Threat >= 0.9f);
    }

    public static void CprBlocked_InSimplePhysics() =>
        Check.False(Sel(Arrest(), Fx.Medic(simplePhysics: true)).Ranked.Any(c => c.Intervention.Id == "cpr"));

    public static void CprChosen_WhenNothingElseAvailable() => Check.Equal("cpr", Sel(Arrest(), Fx.Medic()).Chosen!.Intervention.Id);

    // ETR do AED a 15 s ≈ 30,9 s contra RCP ≈ 125 s (skill 60): o socorrista sozinho vai buscar o AED.
    public static void ReachableAed_BeatsIndefiniteCpr() =>
        Check.Equal("aed", Sel(Arrest(), Fx.Medic(), Fx.InWorld("aed", 15)).Chosen!.Intervention.Id);

    // skill 60 → P = 0,3. Sem a regra de carga, o AED venceria (ETR 15,9 s contra 20,2 s); com 1 choque, 1 − 0,7¹ = 0,3 < 0,5 → adrenalina.
    public static void AedWithOneChargeLeft_PrefersAdrenalinePath() =>
        Check.Equal("adrenaline", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 1), Fx.InWorld("adrenaline", 15)).Chosen!.Intervention.Id);

    public static void AedWithoutCharge_IsNeverChosen() =>
        Check.False(Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0)).Ranked.Any(c => c.Intervention.Id == "aed"));

    public static void TourniquetInHand_PreemptsArrest_ButNotWhenFarAway()
    {
        var s = Snap.Patient().WithBody("cardiacarrest", 100).With("arterialcut", BodySite.LeftLeg, 30).Unconscious().At();
        Check.Equal("tourniquet", Sel(s, Fx.Medic(), Fx.InHand("tourniquet"), Fx.InHand("aed")).Chosen!.Intervention.Id);
        Check.Equal("aed", Sel(s, Fx.Medic(), Fx.InWorld("tourniquet", 20), Fx.InHand("aed")).Chosen!.Intervention.Id);
    }

    // Relato do usuário: RCP liga-desliga e médico parado ao lado. Na parada, o NT tira a consciência em segundos: o "acordado"
    // do jogo base nesse intervalo não pode tirar a RCP dos candidatos.
    public static void Cpr_ArrestWhileStillConscious_IsChosen() =>
        Check.Equal("cpr", Sel(Snap.Patient().WithBody("cardiacarrest", 100).At(), Fx.Medic()).Chosen?.Intervention.Id);

    public static void Cpr_FibrillationJustWokeUp_KeepsCpr() =>
        Check.True(Sel(Snap.Patient().WithBody("fibrillation", 20).RecentlyIncapacitated().At(), Fx.Medic()).Ranked.Any(c => c.Intervention.Id == "cpr"));

    public static void Cpr_FibrillationAwake_Blocked() =>
        Check.False(Sel(Snap.Patient().WithBody("fibrillation", 20).At(), Fx.Medic()).Ranked.Any(c => c.Intervention.Id == "cpr"));

    // A regra de carga do AED só vale com uma adrenalina que dê para usar agora.
    public static void LowChargeAed_AdrenalineStillActing_KeepsAed() =>
        Check.Equal("aed", Sel(Snap.Patient().WithBody("cardiacarrest", 100).WithBody("afadrenaline", 40).Unconscious().At(), Fx.Medic(),
            Fx.InHand("aed", charges: 1), Fx.InHand("adrenaline", 101)).Chosen?.Intervention.Id);

    public static void LowChargeAed_AdrenalineLockedOut_KeepsAed()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "adrenaline", BodySite.Body, 0, 2, 0).Id, 0);
        var s = Snap.Patient().WithBody("cardiacarrest", 100).Unconscious().At(10);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, null), Fx.Medic(), [Fx.InHand("aed", charges: 1), Fx.InHand("adrenaline", 101)],
            h, 10, null, Fx.Nt);
        Check.Equal("aed", r.Chosen?.Intervention.Id);
    }

    // Foco na parada: sem circulação, ventilar, transfundir e enfaixar um corte pequeno não mudam nada; a RCP continua.
    public static void Arrest_CprBeatsBvmTransfusionAndMinorBleeding()
    {
        var s = Snap.Patient().WithBody("cardiacarrest", 100).WithBody("respiratoryarrest", 100).WithBody("bloodloss", 60)
            .With("bleeding", BodySite.LeftArm, 20).Unconscious().At();
        Check.Equal("cpr", Sel(s, Fx.Medic(), Fx.InHand("bvm", 100, ["oxygentank"]), Fx.InHand("antibloodloss2", 101), Fx.InHand("antibleeding1", 102))
            .Chosen?.Intervention.Id);
    }

    // AED em recarga: as compressões continuam até ele ficar pronto.
    public static void CoolingAed_KeepsCpr() =>
        Check.Equal("cpr", Sel(Arrest(), Fx.Medic(), new ItemOption("aed", ItemSource.InHand, 0, 100, Ready: false, Charges: 3)).Chosen?.Intervention.Id);

    // Fibrilação pós-parada com parada respiratória: depois de uma ventilação, o choque vem antes da próxima.
    public static void PostArrestFibrillation_AfterBvm_AedNext()
    {
        var h = new DoseHistory();
        h.MarkTriggered(h.Record(1, 1, "bvm_oxygen", BodySite.Body, 0, 2, 8).Id, 8);
        var s = Snap.Patient().WithBody("fibrillation", 20).WithBody("respiratoryarrest", 100).Unconscious().At(11);
        var r = TreatmentSelector.Select(Assessor.Assess(s, Fx.Nt.Conditions, lastArrestAt: 5), Fx.Medic(),
            [Fx.InHand("aed"), Fx.InHand("bvm", 101, ["oxygentank"])], h, 11, null, Fx.Nt);
        Check.Equal("aed", r.Chosen?.Intervention.Id);
    }

    // Sem parada, a fibrilação não é foco: a ventilação segue competindo.
    public static void Fibrillation_NoArrest_BvmStillCompetes() =>
        Check.Equal("bvm_oxygen", Sel(Snap.Patient().WithBody("fibrillation", 30).WithBody("respiratoryarrest", 100).Unconscious().At(), Fx.Medic(),
            Fx.InHand("bvm", 100, ["oxygentank"])).Chosen?.Intervention.Id);

    // Pedido do usuário: o AED ou o desfibrilador com a bateria gasta ganha uma bateria nova do submarino antes do choque.
    public static void DepletedAedBattery_SwappedWithLooseBattery()
    {
        var r = Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), Fx.InWorld("batterycell", 5, 301));
        Check.Equal("aed", r.Chosen?.Intervention.Id);
        Check.Equal(301, r.Chosen?.Content?.ItemEntityId);
        Check.Null(r.Chosen?.Item?.Charges);
    }

    public static void DepletedAedBattery_FulguriumAccepted() =>
        Check.Equal("fulguriumbatterycell", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), Fx.InWorld("fulguriumbatterycell", 5, 301))
            .Chosen?.Content?.ItemId);

    public static void DepletedAedBattery_NoSpare_NotChosen() =>
        Check.False(Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0)).Ranked.Any(c => c.Intervention.Id == "aed"));

    public static void DepletedDefibrillator_GetsBattery() =>
        Check.Equal(301, Sel(Snap.Patient().WithBody("fibrillation", 30).Unconscious().At(), Fx.Medic(skill: 90),
            Fx.InHand("defibrillator", charges: 0), Fx.InWorld("batterycell", 4, 301)).Ranked.FirstOrDefault(c => c.Intervention.Id == "defibrillator")?.Content?.ItemEntityId);

    // a bateria zerada (a do próprio AED, no inventário) não é refil; a boa do armário é.
    public static void Refill_IgnoresSpentContent()
    {
        var spent = new ItemOption("batterycell", ItemSource.Inventory, 1, 300, Ready: false, Charges: 0);
        Check.Equal(301, Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), spent, Fx.InWorld("batterycell", 6, 301, charges: 5)).Chosen?.Content?.ItemEntityId);
    }

    // a carga da bateria nova passa ao AED preparado; com um choque só e adrenalina à mão, a adrenalina vem antes.
    public static void WeakSpareBattery_KeepsAdrenalinePreference() =>
        Check.Equal("adrenaline", Sel(Arrest(), Fx.Medic(), Fx.InHand("aed", charges: 0), Fx.InWorld("batterycell", 6, 301, charges: 1), Fx.InHand("adrenaline", 102))
            .Chosen?.Intervention.Id);
}
