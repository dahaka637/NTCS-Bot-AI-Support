using Barotrauma;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>
/// Falas de continuidade dos bots (Task 20), controladas por <c>ntcsbotai.speech</c>. O intervalo vale para a tripulação inteira:
/// o do jogo (<c>Character.Speak</c>) é por personagem, e quatro bots pedindo o mesmo item virava ruído. Português com o jogo
/// em português; inglês nos demais.
/// </summary>
internal static class Speech
{
    private const double ImmediateCooldown = 15;
    private const double MissingItemCooldown = 120;
    private const double EscalationCooldown = 120;
    private const double UnreachableCooldown = 60;
    private const double ActingMedicCooldown = 120;
    private const double SurgeryCooldown = 60;
    private const double SurgeryNeedCooldown = 120;

    // Chave → última fala (Timing.TotalTime, monotônico entre rodadas). Zerado no Reset do Runtime.
    private static readonly Dictionary<string, double> LastSaid = new();

    // Body é sistêmico (remédio, soro): a fala não cita parte do corpo.
    private static readonly Dictionary<BodySite, (string Pt, string En)> Sites = new()
    {
        [BodySite.Head] = ("na cabeça", "head"),
        [BodySite.Torso] = ("no tronco", "torso"),
        [BodySite.LeftArm] = ("no braço esquerdo", "left arm"),
        [BodySite.RightArm] = ("no braço direito", "right arm"),
        [BodySite.LeftLeg] = ("na perna esquerda", "left leg"),
        [BodySite.RightLeg] = ("na perna direita", "right leg"),
    };

    private static readonly Dictionary<string, (string Pt, string En)> Procedures = new()
    {
        ["repair_artery"] = ("reparo da artéria", "artery repair"),
        ["repair_carotid"] = ("reparo da carótida", "carotid repair"),
        ["repair_aorta"] = ("reparo da aorta", "aortic repair"),
        ["repair_internal_bleeding"] = ("contenção do sangramento interno", "internal bleeding repair"),
        ["repair_stroke"] = ("cirurgia do AVC", "stroke surgery"),
        ["osteosynthesis"] = ("fixação da fratura", "fracture fixation"),
        ["spinal_implant"] = ("implante na coluna", "spinal implant"),
        ["drain_chest"] = ("dreno no tórax", "chest drain"),
        ["amputation"] = ("amputação do membro necrosado", "amputation of the necrotic limb"),
        ["close_incision"] = ("fechar a incisão", "closing the incision"),
    };

    /// <summary>Uma fala por ocorrência: a mesma chave, dita por qualquer bot, só volta depois do intervalo.</summary>
    internal static void SayOnce(Character speaker, string key, string text, double cooldownSeconds)
    {
        if (!Settings.Speech || Runtime.IsMultiplayerClient) return;
        var now = RoundCoordinator.Now;
        if (LastSaid.TryGetValue(key, out var at) && now - at < cooldownSeconds) return;
        LastSaid[key] = now;
        speaker.Speak(text, null, 0, $"ntcsbotai.{key}".ToIdentifier(), (float)cooldownSeconds);
    }

    internal static void Reset() => LastSaid.Clear();

    /// <summary>Início de intervenção num paciente com ameaça imediata: "Torniquete no braço esquerdo de Fulano!".</summary>
    internal static void Immediate(Character medic, Character patient, Candidate chosen)
    {
        var what = chosen.Item?.ItemId is { } itemId ? ItemName(itemId) : chosen.Intervention.Id == "cpr" ? T("RCP", "CPR") : chosen.Intervention.Id;
        var text = Sites.TryGetValue(chosen.Site, out var site)
            ? T($"{what} {site.Pt} de {patient.Name}!", $"{what} on {patient.Name}'s {site.En}!")
            : T($"{what} em {patient.Name}!", $"{what} on {patient.Name}!");
        SayOnce(medic, $"immediate.{patient.ID}", text, ImmediateCooldown);
    }

    internal static void ActingMedic(Character medic) =>
        SayOnce(medic, $"acting.{medic.ID}", T("Estamos sem médico: eu cuido dos feridos.", "We have no medic: I'll look after the wounded."), ActingMedicCooldown);

    internal static void MissingItem(Character medic, string itemId) =>
        SayOnce(medic, $"need.{itemId}", T($"Precisamos de {ItemName(itemId)}!", $"We need {ItemName(itemId)}!"), MissingItemCooldown);

    internal static void Escalation(Character medic, Character patient) =>
        SayOnce(medic, $"surgery.{patient.ID}", T($"{patient.Name} precisa de cirurgia.", $"{patient.Name} needs surgery."), EscalationCooldown);

    internal static void Operating(Character medic, Character patient, string procedureId)
    {
        var (pt, en) = Procedures.TryGetValue(procedureId, out var name) ? name : (procedureId, procedureId);
        SayOnce(medic, $"operate.{patient.ID}", T($"Vou operar {patient.Name}: {pt}.", $"Operating on {patient.Name}: {en}."), SurgeryCooldown);
    }

    internal static void SurgeryDone(Character medic, Character patient) =>
        SayOnce(medic, $"operated.{patient.ID}", T($"Cirurgia de {patient.Name} concluída.", $"{patient.Name}'s surgery is done."), SurgeryCooldown);

    internal static void SurgeryNeeds(Character medic, Character patient, string itemId) =>
        SayOnce(medic, $"surgery-need.{itemId}", T($"Precisamos de {ItemName(itemId)} para operar {patient.Name}.",
            $"We need {ItemName(itemId)} to operate on {patient.Name}."), SurgeryNeedCooldown);

    internal static void Unreachable(Character medic, Character patient) =>
        SayOnce(medic, $"unreachable.{patient.ID}", T($"Não consigo chegar até {patient.Name}.", $"I can't reach {patient.Name}."), UnreachableCooldown);

    private static string ItemName(string itemId) =>
        ItemPrefab.Prefabs.TryGet(itemId.ToIdentifier(), out var prefab) ? prefab.Name.Value : itemId;

    private static string T(string pt, string en) =>
        GameSettings.CurrentConfig.Language.Value.Value?.Contains("Portuguese", StringComparison.OrdinalIgnoreCase) == true ? pt : en;
}
