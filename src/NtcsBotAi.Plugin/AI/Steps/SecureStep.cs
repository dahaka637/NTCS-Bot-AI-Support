using System.Collections.Immutable;
using Barotrauma;
using Barotrauma.Items.Components;
using NtcsBotAi.Core;
using Microsoft.Xna.Framework;

namespace NtcsBotAi;

/// <summary>
/// Assegura o paciente incapacitado antes de tratar (mesma lógica do resgate do jogo base). Traje sem oxigênio: põe o tanque
/// que estiver à mão; sem tanque e com ar para respirar, tira o traje; senão, depois do arrasto, busca um tanque no submarino.
/// Compartimento perigoso: arrasta o paciente até o mais seguro por perto.
/// </summary>
internal sealed class SecureStep : IStepHandler
{
    /// <summary>Abaixo disto o compartimento é perigoso (mesmo corte do jogo base).</summary>
    private const float UnsafeHullSafety = 40;

    private const float PatientReach = 100;

    /// <summary>Até quantas conexões de distância procurar um compartimento seguro.</summary>
    private const int SafeHullSearchDepth = 5;

    /// <summary>Água no chão, em %, que já afoga quem está deitado desacordado.</summary>
    private const float ProneWaterPercent = 10;

    /// <summary>Depois de assegurar, de quanto em quanto tempo conferir de novo o local (a água pode subir).</summary>
    internal const double SecureRetrySeconds = 15;

    /// <summary>Razão do ConvertUnits do Farseer (unidades de simulação → de tela), que o NtcsBotAi não referencia.</summary>
    private const float SimToDisplayUnits = 100;
    private const float ProgressBucket = 100;

    /// <summary>Oxigênio do compartimento a partir do qual o jogo base tira o traje vazio do paciente.</summary>
    private const float BreathableOxygen = 30;

    private const string OxygenTankId = "oxygentank";

    /// <summary>Depois de uma busca sem tanque, quanto esperar para tentar de novo.</summary>
    private const double SuitRetrySeconds = 30;

    /// <summary>Carga mínima, em %, do tanque buscado no submarino.</summary>
    private const float MinTankPercent = 10;

    public SessionStep Step => SessionStep.Secure;

    /// <summary>Oxigênio do paciente abaixo do qual o traje sem ar já o sufoca, acordado ou não.</summary>
    private const float SuffocatingOxygen = 50;

    /// <summary>Paciente incapacitado num compartimento perigoso, ou sufocando num traje sem oxigênio.</summary>
    internal static bool Needed(Character medic, Character patient) =>
        patient != medic && (Incapacitated(patient) && HullUnsafe(medic, patient) || SuitNeedsHelp(patient));

    /// <summary>Hora de assegurar: perigo fora da espera depois de uma tentativa, ou traje sem ar (o critério do passo de buscar e da cirurgia).</summary>
    internal static bool Due(StepContext ctx) =>
        Needed(ctx.Medic, ctx.Patient) && (!ctx.Session.Secured || ctx.Now >= ctx.Session.SecureRetryAt) || SuitNeedsAir(ctx);

    /// <summary>Traje sem oxigênio com o paciente desacordado ou já sufocando, fora da espera depois de uma busca sem tanque.</summary>
    internal static bool SuitNeedsAir(StepContext ctx) =>
        ctx.Patient != ctx.Medic && ctx.Now >= ctx.Session.SuitRetryAt && SuitNeedsHelp(ctx.Patient);

    // Sob o NT, o paciente em fibrilação conta como acordado no jogo base e não tira o traje sozinho: o oxigênio caindo basta.
    private static bool SuitNeedsHelp(Character patient) =>
        SuitWithoutOxygen(patient) is not null && (Incapacitated(patient) || patient.Oxygen < SuffocatingOxygen);

    /// <summary>Com a tolerância do coordenador: o paciente em parada não sai do passo só porque "acordou" por um instante.</summary>
    private static bool Incapacitated(Character patient) =>
        Runtime.Round?.RecentlyIncapacitated(patient, RoundCoordinator.Now) ?? patient.IsIncapacitated;

    public void Enter(StepContext ctx)
    {
        ctx.Session.SafeHullId = null;
        ctx.Session.UnreachableHulls.Clear();
        ctx.Session.FetchingTank = false;
    }

    public StepResult Tick(StepContext ctx)
    {
        if (!Needed(ctx.Medic, ctx.Patient))
            return StepResult.Advance(SessionStep.Acquire, $"paciente em local seguro (desacordado {Incapacitated(ctx.Patient)}, traje sem ar {SuitWithoutOxygen(ctx.Patient) is not null}, oxigênio {ctx.Patient.Oxygen:0})");
        var session = ctx.Session;
        var suit = SuitWithoutOxygen(ctx.Patient);

        // A busca do tanque leva o médico para longe do paciente: continua antes de qualquer coisa que o traga de volta.
        if (session.FetchingTank) return FetchTank(ctx, suit);
        if (ctx.Medic.SelectedCharacter != ctx.Patient && !ctx.Medic.CanInteractWith(ctx.Patient)) return ReachPatient(ctx);

        if (suit is not null)
        {
            if ((FindOxygenTank(ctx.Patient) ?? FindOxygenTank(ctx.Medic)) is { } tank
                && !ctx.Round.Failures.Has(FailureMemory.UnreachableItem(ctx.Medic.ID, tank.ID), ctx.Now)
                && SwapTank(ctx, suit, tank) is { } swapping) return swapping;
            // Como o jogo base: sem tanque à mão e com ar para respirar, o traje vazio só sufoca o paciente.
            if (BreathableWithoutGear(ctx.Patient))
            {
                suit.Drop(ctx.Medic);
                ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"{suit.Name} sem oxigênio retirado");
                return StepResult.Running();
            }
        }

        // Arrasta até um compartimento mais seguro; quando não há um (ou o arrasto acabou), o atual fica. O jogo só arrasta
        // quem está desacordado.
        if (Incapacitated(ctx.Patient) && HullUnsafe(ctx.Medic, ctx.Patient) && session.SafeHullId != ctx.Patient.CurrentHull?.ID) return Drag(ctx);

        if (suit is not null)
        {
            session.FetchingTank = true;
            return FetchTank(ctx, suit);
        }
        return StepResult.Advance(SessionStep.Acquire, "sem compartimento mais seguro por perto");
    }

    public void Exit(StepContext ctx)
    {
        ctx.Session.Secured = true;
        ctx.Session.SecureRetryAt = ctx.Now + SecureRetrySeconds;
        FullPhysics.Release(ctx.Medic);
        ctx.CancelChildren();
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
    }

    private static StepResult ReachPatient(StepContext ctx) =>
        ctx.RunChild("goto-patient-secure", () =>
                new AIObjectiveGoTo(ctx.Patient, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier) { CloseEnough = PatientReach }) switch
        {
            ChildState.Failed => StepResult.Fail("inalcançável para assegurar"),
            // Chegou, mas o paciente saiu do alcance (ex.: boiando): a próxima chamada cria outra caminhada.
            ChildState.Completed => Restart(ctx),
            _ => StepResult.Running(),
        };

    private static StepResult Restart(StepContext ctx)
    {
        ctx.CancelChildren();
        return StepResult.Running();
    }

    /// <summary>Põe no traje o tanque que já está com o paciente ou o médico; nulo quando terminou (com ou sem sucesso).</summary>
    private static StepResult? SwapTank(StepContext ctx, Item suit, Item tank)
    {
        if (suit.GetComponent<ItemContainer>() is not { } container) return null;
        AIController.UnequipEmptyItems(ctx.Medic, suit);
        var refill = ctx.RunChild($"oxygen:{tank.ID}", () => new AIObjectiveContainItem(ctx.Medic, tank, container, ctx.Manager));
        if (refill == ChildState.Running) return StepResult.Running();
        if (refill == ChildState.Completed)
        {
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, "tanque do traje trocado");
            return StepResult.Running();
        }
        // Não tenta o mesmo tanque de novo tão cedo: segue para tirar o traje, arrastar ou buscar outro tanque.
        ctx.Round.Failures.Remember(FailureMemory.UnreachableItem(ctx.Medic.ID, tank.ID), ctx.Now, FailureMemory.TtlSeconds);
        ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, "não deu para trocar o tanque do traje");
        return null;
    }

    /// <summary>Sem tanque à mão e sem ar para respirar sem o traje: busca um tanque no submarino (a busca do jogo não tira de ninguém).</summary>
    private static StepResult FetchTank(StepContext ctx, Item? suit)
    {
        var session = ctx.Session;
        if (suit?.GetComponent<ItemContainer>() is not { } container)
        {
            // O traje ganhou oxigênio ou saiu do paciente.
            session.FetchingTank = false;
            return StepResult.Running();
        }
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
        // Cada faixa de 1 m nova do caminho é um marco, para a busca não expirar por "sem progresso".
        ctx.Round.Ownership.ReportProgress(session.Key, $"tank:{(int)(ctx.Medic.WorldPosition.X / ProgressBucket)}:{(int)(ctx.Medic.WorldPosition.Y / ProgressBucket)}", ctx.Now);
        var fetch = ctx.RunChild($"oxygen-fetch:{suit.ID}", () => new AIObjectiveContainItem(ctx.Medic, Tags.OxygenSource, container, ctx.Manager, ctx.PriorityModifier)
        {
            // Nunca o tanque de um traje (nem o do próprio médico, que ficaria sem ar).
            ignoredContainerIdentifiers = ImmutableHashSet.Create(Tags.DivingGear),
            ConditionLevel = MinTankPercent,
        });
        if (fetch == ChildState.Running) return StepResult.Running();
        session.FetchingTank = false;
        if (fetch == ChildState.Completed)
        {
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, "tanque do traje trocado (buscado no submarino)");
            return StepResult.Running();
        }
        Speech.MissingItem(ctx.Medic, OxygenTankId);
        session.SuitRetryAt = ctx.Now + SuitRetrySeconds;
        return StepResult.Advance(SessionStep.Acquire, "sem tanque de oxigênio para o traje");
    }

    private static StepResult Drag(StepContext ctx)
    {
        // Longe dos jogadores o socorrista fica em física simplificada e não arrasta: física completa até sair do passo.
        FullPhysics.Hold(ctx.Medic);
        var session = ctx.Session;
        // Antes de começar, o médico entra no compartimento do paciente: "ir até o seguro" termina assim que ele está lá
        // dentro, e do lado de fora da porta o arrasto acabava na hora, sem mover o paciente.
        if (session.SafeHullId is null && ctx.Patient.CurrentHull is { } patientHull && ctx.Medic.CurrentHull != patientHull)
        {
            if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
            var enter = ctx.RunChild($"enter:{patientHull.ID}", () =>
                new AIObjectiveGoTo(patientHull, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier));
            // Sem conseguir entrar, trata onde o paciente está.
            if (enter == ChildState.Failed) session.SafeHullId = patientHull.ID;
            return StepResult.Running();
        }
        if (ctx.Medic.SelectedCharacter != ctx.Patient)
        {
            ctx.Medic.SelectCharacter(ctx.Patient);
            return StepResult.Running();
        }

        if (session.SafeHullId is null)
        {
            var target = NearestSafeHull(ctx.Medic, ctx.Patient, session.UnreachableHulls) ?? ctx.Patient.CurrentHull;
            session.SafeHullId = target?.ID;
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"assegurar: levar para {target?.DisplayName}");
        }
        if (Entity.FindEntityByID((ushort)session.SafeHullId!.Value) is not Hull safeHull)
        {
            session.SafeHullId = ctx.Patient.CurrentHull?.ID;
            return StepResult.Running();
        }

        // O destino ficou perigoso no caminho (fogo, brecha): escolhe outro.
        if (safeHull != ctx.Patient.CurrentHull && UnsafeFor(ctx.Patient, safeHull, here: false))
        {
            ctx.CancelChildren();
            session.SafeHullId = null;
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"assegurar: {safeHull.DisplayName} ficou perigoso, outro destino");
            return StepResult.Running();
        }
        var bucket = (int)(Vector2.Distance(ctx.Medic.WorldPosition, safeHull.WorldPosition) / ProgressBucket);
        ctx.Round.Ownership.ReportProgress(session.Key, $"secure:{bucket}", ctx.Now);
        var drag = ctx.RunChild($"goto-safe:{safeHull.ID}", () => new AIObjectiveGoTo(safeHull, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier));
        // Sem caminho até este destino (porta trancada), tenta o próximo seguro; sem nenhum, ou se o médico chegou e o paciente ficou
        // para trás, o compartimento do paciente conta como seguro, como no jogo base.
        if (drag == ChildState.Failed && safeHull != ctx.Patient.CurrentHull && session.UnreachableHulls.Add(safeHull.ID))
        {
            ctx.CancelChildren();
            session.SafeHullId = null;
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"assegurar: sem caminho até {safeHull.DisplayName}, outro destino");
            return StepResult.Running();
        }
        if (drag != ChildState.Running) session.SafeHullId = ctx.Patient.CurrentHull?.ID;
        return StepResult.Running();
    }

    /// <summary>Ar para respirar sem traje: sem pressão letal, sem fogo, oxigênio de 30% para cima (o corte do jogo base) e a cabeça fora d'água.</summary>
    private static bool BreathableWithoutGear(Character patient) =>
        patient.CurrentHull is { } hull && hull.LethalPressure <= 0 && hull.FireSources.Count == 0 && hull.OxygenPercentage >= BreathableOxygen
        && !patient.AnimController.HeadInWater;

    private static bool HullUnsafe(Character medic, Character patient) => medic.Submarine is not null && UnsafeHere(patient);

    /// <summary>O compartimento do paciente é perigoso para quem está deitado nele (o mesmo critério do achado <c>unsafe_unconscious</c>).</summary>
    internal static bool UnsafeHere(Character patient) => patient.CurrentHull is { } hull && UnsafeFor(patient, hull, here: true);

    // Fatores do jogo base (CalculateHullSafety, privado) calculados para o paciente. O cache de segurança não serve: o do médico
    // guarda o valor dele (de traje, o compartimento sem oxigênio parece seguro) e o do paciente inconsciente nunca expira.
    private static bool UnsafeFor(Character patient, Hull hull, bool here)
    {
        // Traje sem oxigênio não protege: o paciente vai ter de tirá-lo para respirar.
        var pressureProof = patient.IsProtectedFromPressure && SuitWithoutOxygen(patient) is null;
        if ((hull.LethalPressure > 0 && !pressureProof) || hull.FireSources.Count > 0) return true;
        // Desacordado e deitado: a fórmula do jogo base (feita para quem nada até a superfície) aceitava meio compartimento de
        // água. Aqui, sem traje, cabeça na água, água no chão ou compartimento que enche por natureza (lastro, porão, eclusa)
        // já é perigo; o destino precisa ser seco.
        if (!pressureProof && (hull.IsWetRoom || hull.WaterPercentage >= ProneWaterPercent || here && patient.AnimController.HeadInWater)) return true;
        var oxygen = !patient.NeedsOxygen || patient.CharacterHealth.OxygenLowResistance >= 1 ? 1 : MathHelper.Lerp(0.39f, 1, MathUtils.InverseLerp(30, 70, hull.OxygenPercentage));
        var water = pressureProof ? 1 : MathHelper.Lerp(1, 0.2f, hull.WaterVolume / hull.Volume);
        return oxygen * water * 100 < UnsafeHullSafety;
    }

    // Em vez do FindBestHull do jogo base: ele avalia a segurança para o médico e divide o estado da busca com a fuga do próprio médico.
    // Como lá, ficam de fora os compartimentos baixos demais para o médico em pé e os molhados por natureza (lastro, porão,
    // eclusa), que enchem de água.
    private static Hull? NearestSafeHull(Character medic, Character patient, IReadOnlySet<int> unreachable)
    {
        var minHeight = medic.AnimController.ColliderHeightFromFloor * SimToDisplayUnits * 2;
        return patient.CurrentHull?.GetConnectedHulls(includingThis: false, SafeHullSearchDepth)
            .Where(h => !unreachable.Contains(h.ID) && !h.IsWetRoom && h.Rect.Height >= minHeight && !UnsafeFor(patient, h, here: false))
            .MinBy(h => Vector2.DistanceSquared(h.WorldPosition, patient.WorldPosition));
    }

    /// <summary>Traje de mergulho vestido sem nenhuma fonte de oxigênio com carga.</summary>
    internal static Item? SuitWithoutOxygen(Character patient)
    {
        if (!HumanAIController.HasItem(patient, Tags.HeavyDivingGear, out var suits, requireEquipped: true)
            && !HumanAIController.HasItem(patient, Tags.LightDivingGear, out suits, requireEquipped: true)) return null;
        return suits.FirstOrDefault(s => s.OwnInventory?.AllItems.Any(i => i.HasTag(Tags.OxygenSource) && i.ConditionPercentage > 0) != true);
    }

    /// <summary>Tanque com carga que não esteja dentro de um traje.</summary>
    private static Item? FindOxygenTank(Character character) =>
        character.Inventory.FindItem(i => i.HasTag(Tags.OxygenSource) && i.ConditionPercentage > 1
            && !(i.ParentInventory?.Owner is Item owner && owner.HasTag(Tags.DivingGear)), recursive: true);
}
