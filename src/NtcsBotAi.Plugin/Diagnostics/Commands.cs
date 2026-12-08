using Barotrauma;
using Barotrauma.Plugins;
using NtcsBotAi.Core;

namespace NtcsBotAi;

/// <summary>Comando de console <c>ntcsbotai</c>: <c>status</c>, <c>why</c>, <c>patient</c> e, com <c>ntcsbotai.debug</c> ligado, <c>debug throw</c> e <c>debug nt-silent</c>.</summary>
internal static class Commands
{
    private const string Name = "ntcsbotai";

    /// <summary>Mais que o limite do disjuntor (20 em 60 s): o suficiente para degradar.</summary>
    private const int DebugThrowCount = 25;

    // O jogo chama o handler sem try/catch: uma exceção aqui derrubaria o cliente.
    internal static void Register(IDebugConsole console) =>
        console.RegisterCommand(Name, "ntcsbotai status | why \"<bot>\" | patient \"<nome>\" | debug throw | debug nt-silent (com ntcsbotai.debug ligado)", CommandFlags.None,
            args => Guard.Run("comando", () => Run(console, args)));

    internal static void Unregister(IDebugConsole console) => console.DeregisterCommand(Name);

    private static void Run(IDebugConsole console, string[] args)
    {
        switch (args)
        {
            case ["status"]:
                foreach (var line in StatusLines()) console.NewMessage(line);
                break;
            case ["patient", .. var patientName] when patientName.Length > 0:
                foreach (var line in PatientLines(string.Join(' ', patientName))) console.NewMessage(line);
                break;
            case ["why", .. var name] when name.Length > 0:
                foreach (var line in WhyLines(string.Join(' ', name))) console.NewMessage(line);
                break;
            case ["debug", "nt-silent"] when Settings.Debug && !Runtime.IsMultiplayerClient:
                Runtime.DebugNtSilent = !Runtime.DebugNtSilent;
                console.NewMessage($"NtcsBotAi: evidências do NT {(Runtime.DebugNtSilent ? "ignoradas (nt-silent ligado)" : "consideradas de novo")}");
                break;
            case ["debug", "throw"] when Settings.Debug && !Runtime.IsMultiplayerClient:
                for (var i = 0; i < DebugThrowCount; i++)
                    Guard.Run("debug", () => throw new InvalidOperationException("exceção de teste (ntcsbotai debug throw)"));
                break;
            default:
                console.NewMessage(Settings.Debug ? "Uso: ntcsbotai status | why \"<bot>\" | patient \"<nome>\" | debug throw | debug nt-silent" : "Uso: ntcsbotai status | why \"<bot>\" | patient \"<nome>\"");
                break;
        }
    }

    private static List<string> StatusLines()
    {
        var lines = new List<string> { $"v{NtcsBotAiPlugin.Version} ({NtcsBotAiPlugin.Side})" };
        if (Runtime.IsMultiplayerClient)
        {
            lines.Add("inativo neste cliente: no multiplayer, o NtcsBotAi roda no servidor");
            return lines;
        }

        lines.Add($"ativo: {(Runtime.Active ? "sim" : "não")}; degradado: {(Runtime.Degraded ? $"sim ({Runtime.DegradedReason})" : "não")}");
        lines.Add($"configurações: ligado {YesNo(Settings.Enabled)}, não-médicos {YesNo(Settings.Options.NonMedicLifeSaving)}, autocuidado {YesNo(Settings.Options.SelfCare)}, falas {YesNo(Settings.Speech)}, depuração {YesNo(Settings.Debug)}");
        lines.AddRange(Runtime.Probe?.DiagnosticLines() ?? ["sonda: ausente"]);
        lines.Add(Runtime.Surgery is { } surgery ? $"cirurgia: {(surgery.Available ? "disponível" : "indisponível")} ({surgery.Status})" : "cirurgia: ausente");
        if (Runtime.Profile is { } profile)
            lines.Add(Readiness.PackageEnabled(profile.ContentPackageName, out var version)
                ? $"perfil: {profile.ContentPackageName} {version}" : $"perfil: {profile.ContentPackageName} não está ativo");
        var bots = Runtime.InjectedBots.Count == 0 ? "nenhum" : string.Join(", ", Runtime.InjectedBots);
        lines.Add($"injeção: {Runtime.FactoryHits} objetivos desde o carregamento; bots: {bots}");
        if (Runtime.Round is not { } round)
        {
            lines.Add("rodada: nenhuma");
            return lines;
        }
        var mandates = round.Ownership.Mandates.Select(m => $"{Trace.NameOf(m.Key.MedicId)} → {Trace.NameOf(m.Key.PatientId)}{(m.Suspended ? " (suspensa)" : "")}").ToList();
        lines.Add($"posses: {(mandates.Count == 0 ? "nenhuma" : string.Join("; ", mandates))}");
        var assigned = round.Assignments.Select(a => $"{Trace.NameOf(a.Key)} ← {Trace.NameOf(a.Value)}").ToList();
        lines.Add($"atribuições: {(assigned.Count == 0 ? "nenhuma" : string.Join("; ", assigned))}");
        if (round.ActingMedics.Count > 0)
            lines.Add($"médico substituto: {string.Join(", ", round.ActingMedics.Values.Select(Trace.NameOf))}");
        var disabled = round.Report.DisabledConditions.Concat(round.Report.DisabledInterventions).ToList();
        lines.Add($"catálogo: {round.ActiveCatalog.Interventions.Count} intervenções ativas{(disabled.Count == 0 ? "" : $"; desativadas: {string.Join(", ", disabled)}")}");
        if (round.ModUnresponsive) lines.Add("NT sem resposta: intervenções que dependem do handler do NT desativadas");
        if (Runtime.DebugNtSilent) lines.Add("depuração: nt-silent ligado (evidências ignoradas)");
        lines.Add($"tick médio: {round.AverageTickMs:0.000} ms");
        return lines;
    }

    /// <summary>Leituras, achados, categoria, última seleção e tentativas de dose do paciente.</summary>
    private static string YesNo(bool value) => value ? "sim" : "não";

    internal static List<string> PatientLines(string name)
    {
        var patient = Character.CharacterList.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (patient is null) return [$"personagem \"{name}\" não encontrado"];
        if (Runtime.Round is not { } round || round.AssessmentOf(patient.ID) is not { } assessment) return ["sem leitura do paciente nesta rodada"];
        var lines = new List<string> { $"{patient.Name}: categoria {assessment.Category}, ameaça máxima {assessment.MaxThreat:0.00}" };
        if (assessment.Prognosis is { SecondsToDeath: < float.PositiveInfinity } prognosis)
            lines.Add($"prognóstico: morte em ~{prognosis.SecondsToDeath:0} s sem tratamento; reverter leva ~{prognosis.ReversalSeconds:0} s{(prognosis.Expectant ? "; expectante (atende depois dos recuperáveis)" : "")}");
        var readings = assessment.Snapshot.Readings.Where(r => r.Strength >= 0.1f).OrderBy(r => r.Site).Select(r => $"{r.Id} {r.Strength:0.#} ({r.Site})");
        lines.Add($"leituras: {string.Join(", ", readings)}");
        foreach (var finding in assessment.Findings) lines.Add($"achado: {finding.ConditionId} em {finding.Site}, ameaça {finding.Threat:0.00} ({finding.Tier})");
        if (round.LastSelection.TryGetValue(patient.ID, out var selection))
        {
            lines.Add($"última escolha: {(selection.Chosen is { } c ? $"{c.Intervention.Id} em {c.Site}, pontuação {c.Score:0.000}" : "nenhuma")}");
            foreach (var (id, reason) in selection.Rejected.Distinct().Take(6)) lines.Add($"rejeitada: {id} ({reason})");
        }
        foreach (var session in round.Sessions.Where(x => x.Outcome is null && x.Key.PatientId == patient.ID && x.Surgery is not null))
        {
            var surgery = session.Surgery!;
            var plan = round.ActiveCatalog.FindProcedure(surgery.ProcedureId) is { } procedure ? ProcedurePlanner.Next(procedure, assessment.Snapshot, surgery.Site) : default;
            lines.Add($"cirurgia: {surgery.ProcedureId} em {surgery.Site} por {Trace.NameOf(session.Key.MedicId)}; próxima etapa {plan.Step?.Id ?? "-"} ({plan.Kind})"
                + (surgery.Closing is { } closing ? $"; fechando: {closing}" : "") + (surgery.PausedStages is not null ? "; pausada (jogador)" : ""));
        }
        if (round.LastProcedureSelection.TryGetValue(patient.ID, out var procedures))
            foreach (var (id, reason) in procedures.Rejected.Distinct().Take(4)) lines.Add($"cirurgia recusada: {id} ({reason})");
        foreach (var attempt in round.Doses.For(patient.ID).TakeLast(6))
            lines.Add($"tentativa: {attempt.InterventionId} em {attempt.Site}, {attempt.State}, registrada em {attempt.RecordedAt:0.0} s");
        return lines;
    }

    /// <summary>Sessão aberta e as últimas 10 decisões do bot.</summary>
    internal static List<string> WhyLines(string name)
    {
        var bot = Character.CharacterList.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (bot is null) return [$"personagem \"{name}\" não encontrado"];
        if (Runtime.Round is not { } round) return ["sem rodada em andamento"];
        var lines = new List<string> { $"{bot.Name}:" };
        if (bot.AIController is HumanAIController ai)
        {
            var manager = ai.ObjectiveManager;
            foreach (var rescue in manager.Objectives.Concat(manager.CurrentOrders.Select(o => o.Objective)).OfType<MedicRescueAllObjective>().Distinct())
                lines.Add($"instância: {(rescue.IsOrderInstance ? "ordem" : "autônoma")}, prioridade {rescue.Priority:0}, canônica {(rescue.IsCanonical ? "sim" : "não")}");
            lines.Add($"mandato: {DutyReader.Mandate(bot, manager)}");
        }
        foreach (var s in round.Sessions.Where(s => s.Key.MedicId == bot.ID && s.Outcome is null))
            lines.Add($"sessão: {Trace.NameOf(s.Key.PatientId)}, passo {s.Step}, posse {(round.Ownership.IsOwner(s.Key) ? "sim" : "não")}");
        lines.AddRange(round.Trace.ForMedic(bot.ID).TakeLast(10));
        return lines;
    }
}
