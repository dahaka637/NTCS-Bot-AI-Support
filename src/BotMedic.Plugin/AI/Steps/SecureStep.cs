using Barotrauma;
using Barotrauma.Items.Components;
using Microsoft.Xna.Framework;

namespace BotMedic;

/// <summary>
/// Assegura o paciente incapacitado antes de tratar (mesma lógica do resgate do jogo base): repõe o oxigênio do traje e,
/// se o compartimento for perigoso, arrasta o paciente até o compartimento mais seguro.
/// </summary>
internal sealed class SecureStep : IStepHandler
{
    /// <summary>Abaixo disto o compartimento é perigoso (mesmo corte do jogo base).</summary>
    private const float UnsafeHullSafety = 40;

    private const float PatientReach = 100;

    /// <summary>Até quantas conexões de distância procurar um compartimento seguro.</summary>
    private const int SafeHullSearchDepth = 3;

    /// <summary>Razão do ConvertUnits do Farseer (unidades de simulação → de tela), que o BotMedic não referencia.</summary>
    private const float SimToDisplayUnits = 100;
    private const float ProgressBucket = 100;

    public SessionStep Step => SessionStep.Secure;

    /// <summary>Paciente incapacitado num compartimento perigoso ou com o traje sem oxigênio.</summary>
    internal static bool Needed(Character medic, Character patient) =>
        patient != medic && patient.IsIncapacitated && (HullUnsafe(medic, patient) || SuitWithoutOxygen(patient) is not null);

    public void Enter(StepContext ctx)
    {
        ctx.Session.SafeHullId = null;
    }

    public StepResult Tick(StepContext ctx)
    {
        if (!Needed(ctx.Medic, ctx.Patient)) return StepResult.Advance(SessionStep.Acquire, "paciente em local seguro");

        if (SuitWithoutOxygen(ctx.Patient) is { } suit && ctx.Medic.CanInteractWith(ctx.Patient)
            && (FindOxygenTank(ctx.Patient) ?? FindOxygenTank(ctx.Medic)) is { } tank && suit.GetComponent<ItemContainer>() is { } container)
        {
            AIController.UnequipEmptyItems(ctx.Medic, suit);
            var refill = ctx.RunChild($"oxygen:{tank.ID}", () => new AIObjectiveContainItem(ctx.Medic, tank, container, ctx.Manager));
            if (refill == ChildState.Running) return StepResult.Running();
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, refill == ChildState.Completed ? "tanque do traje trocado" : "não deu para trocar o tanque do traje");
        }
        if (!HullUnsafe(ctx.Medic, ctx.Patient)) return StepResult.Advance(SessionStep.Acquire, "paciente em local seguro");

        if (ctx.Medic.SelectedCharacter != ctx.Patient)
        {
            if (ctx.Medic.CanInteractWith(ctx.Patient))
            {
                ctx.Medic.SelectCharacter(ctx.Patient);
                return StepResult.Running();
            }
            return ctx.RunChild("goto-patient-secure", () =>
                    new AIObjectiveGoTo(ctx.Patient, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier) { CloseEnough = PatientReach }) switch
            {
                ChildState.Failed => StepResult.Fail("inalcançável para arrastar"),
                _ => StepResult.Running(),
            };
        }

        var session = ctx.Session;
        if (session.SafeHullId is null)
        {
            var target = NearestSafeHull(ctx.Medic, ctx.Patient) ?? ctx.Patient.CurrentHull;
            session.SafeHullId = target?.ID;
            ctx.Round.Trace.Add(ctx.Medic.ID, ctx.Patient.ID, $"assegurar: levar para {target?.DisplayName}");
        }

        if (Entity.FindEntityByID((ushort)session.SafeHullId!.Value) is not Hull safeHull || ctx.Patient.CurrentHull == safeHull)
            return StepResult.Advance(SessionStep.Acquire, "paciente levado a local seguro");

        var bucket = (int)(Vector2.Distance(ctx.Medic.WorldPosition, safeHull.WorldPosition) / ProgressBucket);
        ctx.Round.Ownership.ReportProgress(session.Key, $"secure:{bucket}", ctx.Now);
        var drag = ctx.RunChild($"goto-safe:{safeHull.ID}", () => new AIObjectiveGoTo(safeHull, ctx.Medic, ctx.Manager, repeat: false, getDivingGearIfNeeded: true, ctx.PriorityModifier));
        // Sem caminho (ou o médico chegou e o paciente ficou para trás), o compartimento do paciente conta como seguro, como no jogo base.
        if (drag != ChildState.Running) session.SafeHullId = ctx.Patient.CurrentHull?.ID;
        return StepResult.Running();
    }

    public void Exit(StepContext ctx)
    {
        ctx.Session.Secured = true;
        ctx.CancelChildren();
        if (ctx.Medic.SelectedCharacter == ctx.Patient) ctx.Medic.DeselectCharacter();
    }

    private static bool HullUnsafe(Character medic, Character patient) =>
        medic.Submarine is not null && patient.CurrentHull is { } hull && UnsafeFor(patient, hull);

    // Fatores do jogo base (CalculateHullSafety, privado) calculados para o paciente. O cache de segurança não serve: o do médico
    // guarda o valor dele (de traje, o compartimento sem oxigênio parece seguro) e o do paciente inconsciente nunca expira.
    private static bool UnsafeFor(Character patient, Hull hull)
    {
        var pressureProof = patient.IsProtectedFromPressure;
        if ((hull.LethalPressure > 0 && !pressureProof) || hull.FireSources.Count > 0) return true;
        var oxygen = !patient.NeedsOxygen || patient.CharacterHealth.OxygenLowResistance >= 1 ? 1 : MathHelper.Lerp(0.39f, 1, MathUtils.InverseLerp(30, 70, hull.OxygenPercentage));
        var water = pressureProof ? 1 : MathHelper.Lerp(1, 0.2f, hull.WaterVolume / hull.Volume);
        return oxygen * water * 100 < UnsafeHullSafety;
    }

    // Em vez do FindBestHull do jogo base: ele avalia a segurança para o médico e divide o estado da busca com a fuga do próprio médico.
    // Como lá, ficam de fora os compartimentos baixos demais para o médico em pé e os molhados por natureza (lastro, porão,
    // eclusa), que enchem de água.
    private static Hull? NearestSafeHull(Character medic, Character patient)
    {
        var minHeight = medic.AnimController.ColliderHeightFromFloor * SimToDisplayUnits * 2;
        return patient.CurrentHull?.GetConnectedHulls(includingThis: false, SafeHullSearchDepth)
            .Where(h => !h.IsWetRoom && h.Rect.Height >= minHeight && !UnsafeFor(patient, h))
            .MinBy(h => Vector2.DistanceSquared(h.WorldPosition, patient.WorldPosition));
    }

    /// <summary>Traje de mergulho vestido sem nenhuma fonte de oxigênio com carga.</summary>
    private static Item? SuitWithoutOxygen(Character patient)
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
