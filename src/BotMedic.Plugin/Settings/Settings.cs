using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using BotMedic.Core;

namespace BotMedic;

/// <summary>
/// Configurações do BotMedic no menu do jogo (FR-14). Os bots rodam no servidor, então vale o valor dele
/// (<see cref="SettingSyncMode.ServerAuthority"/>); clientes com permissão de configurar o servidor podem mudar.
/// O jogo carrega os valores salvos nestas mesmas instâncias depois do Init.
/// </summary>
internal static class Settings
{
    private static BooleanSetting? enabled;
    private static BooleanSetting? nonMedic;
    private static BooleanSetting? selfCare;
    private static BooleanSetting? speech;
    private static BooleanSetting? debug;
    private static BotMedicOptions options = new();

    internal static void Register(ISettingsService service)
    {
        service.RegisterSetting(enabled = Create("botmedic.enabled", true, "BotMedic: ligado",
            "Bots prestam primeiros socorros com o BotMedic. Desligado, eles largam os atendimentos na hora."));
        service.RegisterSetting(nonMedic = Create("botmedic.nonmedic", true, "BotMedic: ajuda de não-médicos",
            "Sem médico disponível, outros bots socorrem ameaças imediatas à vida (ex.: torniquete num corte arterial). Sem médico bot consciente na equipe, o bot com mais medicina assume como médico substituto."));
        service.RegisterSetting(selfCare = Create("botmedic.selfcare", true, "BotMedic: autocuidado",
            "Bots feridos sem médico disponível tratam a si mesmos."));
        service.RegisterSetting(speech = Create("botmedic.speech", true, "BotMedic: falas",
            "Os bots anunciam o que estão fazendo no chat."));
        service.RegisterSetting(debug = Create("botmedic.debug", false, "BotMedic: comandos de depuração",
            "Habilita os subcomandos \"botmedic debug\" no console."));
    }

    internal static bool Enabled => enabled?.Value ?? true;

    internal static bool Speech => speech?.Value ?? true;

    /// <summary>Habilita os subcomandos <c>botmedic debug</c>.</summary>
    internal static bool Debug => debug?.Value ?? false;

    /// <summary>Opções da política; a mesma instância enquanto as configurações não mudam (lido todo quadro, sem alocar).</summary>
    internal static BotMedicOptions Options
    {
        get
        {
            var nonMedicValue = nonMedic?.Value ?? true;
            var selfCareValue = selfCare?.Value ?? true;
            if (options.NonMedicLifeSaving != nonMedicValue || options.SelfCare != selfCareValue)
                options = new BotMedicOptions(nonMedicValue, selfCareValue);
            return options;
        }
    }

    internal static void Detach()
    {
        enabled = nonMedic = selfCare = speech = debug = null;
        options = new();
    }

    private static BooleanSetting Create(string id, bool defaultValue, string label, string tooltip) => new(id.ToIdentifier(), defaultValue, label)
    {
        ToolTip = tooltip,
        ShowInUI = true,
        SyncMode = SettingSyncMode.ServerAuthority,
        IsAllowedToSet = (_, client) => client is null || client.HasPermission(ClientPermissions.ManageSettings),
    };
}
