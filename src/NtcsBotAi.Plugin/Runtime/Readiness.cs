using Barotrauma;

namespace NtcsBotAi;

/// <summary>Prontidão do perfil no jogo: o pacote de conteúdo do mod médico está ativo, e em qual versão.</summary>
internal static class Readiness
{
    internal static bool PackageEnabled(string packageName, out string? version)
    {
        var package = ContentPackageManager.EnabledPackages.All.FirstOrDefault(p => p.Name == packageName);
        version = package?.ModVersion;
        return package is not null;
    }
}
