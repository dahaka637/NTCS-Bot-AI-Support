using System.Text.RegularExpressions;

namespace NtcsBotAi.Tests;

public static class CatalogTests
{
    public static void Validate_DisablesInterventionWithMissingItem_KeepsOthers()
    {
        var valid = Fx.Nt.Validate(_ => true, item => item != "tourniquet", out var rep);
        Check.True(rep.DisabledInterventions.Contains("tourniquet"));
        Check.True(valid.Interventions.Any(i => i.Id == "bandage"));
    }

    public static void Validate_DisablesConditionWithMissingAffliction()
    {
        Fx.Nt.Validate(a => a != "arterialcut", _ => true, out var rep);
        Check.True(rep.DisabledConditions.Contains("arterial_bleed"));
    }

    public static void WithoutInterventions_KeepsConditionsAndTheRest()
    {
        var reduced = Fx.Nt.WithoutInterventions(i => i.UsesProfileHandler);
        Check.Equal(Fx.Nt.Conditions.Count, reduced.Conditions.Count);
        Check.Equal("antibiotic_glue,cpr,naloxone,bvm_oxygen,bvm_oxygenite,morphine,calyxanide,cyanide_antidote,sufforin_antidote,morbusine_antidote,"
            + "deliriumine_antidote,antirad,antibiotics", string.Join(",", reduced.Interventions.Select(i => i.Id)));
    }

    public static void AllDefaultIdsAreNonEmptyAndUnique()
    {
        var ids = Fx.Nt.Interventions.Select(i => i.Id).Concat(Fx.Nt.Conditions.Select(c => c.Id)).Concat(Fx.Nt.Procedures.Select(p => p.Id)).ToList();
        Check.Equal(ids.Count, ids.Distinct().Count());
        Check.True(ids.All(s => !string.IsNullOrWhiteSpace(s)));
    }

    // Only runs with NTCS_CONTENT_DIR and BAROTRAUMA_CONTENT_DIR set (NT CS and base-game content); without them, it shows up as SKIPPED.
    public static void InstalledNt_ContainsAllIds()
    {
        var dirs = new[] { "NTCS_CONTENT_DIR", "BAROTRAUMA_CONTENT_DIR" }.Select(Environment.GetEnvironmentVariable).ToArray();
        if (dirs.Any(d => d is null)) Check.Skip("set NTCS_CONTENT_DIR and BAROTRAUMA_CONTENT_DIR");
        var ids = dirs.SelectMany(d => Directory.EnumerateFiles(d!, "*.xml", SearchOption.AllDirectories))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "identifier=\"([^\"]+)\"", RegexOptions.IgnoreCase).Select(m => m.Groups[1].Value.ToLowerInvariant()))
            .ToHashSet();
        var needed = Fx.Nt.Conditions.SelectMany(c => c.RequiredAfflictionIds)
            .Concat(Fx.Nt.Interventions.SelectMany(i => i.RequiredAfflictionIds.Concat(i.ItemIds).Concat(i.RequiredContent.Values.SelectMany(v => v))))
            .Concat(Fx.Nt.Procedures.SelectMany(p => p.RequiredAfflictionIds.Concat(p.Steps.SelectMany(s => s.Tools))))
            .Concat(Fx.Nt.SurgicalStageIds)
            .Concat(Fx.Nt.Observations.SelectMany(o => o.RequiredAfflictionIds.Concat(o.TrackedEpisodes)));
        foreach (var id in needed) Check.True(ids.Contains(id), $"ID missing from the installed content: {id}");
    }
}
