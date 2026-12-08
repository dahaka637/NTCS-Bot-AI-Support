using Barotrauma;
using NtcsBotAi.Core;
using System.Reflection;

namespace NtcsBotAi;

/// <summary>
/// Ferramentas do kit cirúrgico do NT (bisturi, pinça, afastadores, broca, serra) acionadas como o servidor do NT aciona um
/// botão da interface de saúde (pesquisa/04 §1; <c>NT.HUIButtonTreatment</c>): <c>Initialization.NTItemsLoader.Get(id)</c> com
/// <c>ItemUpdateFunctionInfos(null, NTHuman(cirurgião), NTHuman(paciente), membro)</c>, depois das mesmas checagens dele.
/// Tudo por reflexão sobre tipos públicos, sem patch; qualquer falha desliga a cirurgia com o motivo e nunca lança.
/// </summary>
internal sealed class NtSurgeryPort
{
    /// <summary>Alcance e intervalo mínimo entre ações que o servidor do NT exige de um botão.</summary>
    private const float Reach = 200;
    private const double MinIntervalSeconds = 0.4;

    private const string KitId = "surgerykit";

    /// <summary>Recusa pelo intervalo mínimo: tentar no próximo quadro, não é falha.</summary>
    internal const string TooSoon = "cedo demais";

    /// <summary>Ferramenta que prova o registro das rotinas: sem ela o NT ainda não terminou de carregar.</summary>
    private const string ProbeTool = "advscalpel";

    private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

    private object? loader;
    private MethodInfo? get;
    private MethodInfo? humanOf;
    private ConstructorInfo? infos;
    private readonly Dictionary<ushort, double> lastUse = [];

    internal static NtSurgeryPort Create()
    {
        var port = new NtSurgeryPort();
        port.Discover();
        return port;
    }

    internal bool Available => infos is not null;

    internal string Status { get; private set; } = "ainda não procurou o Neurotrauma";

    /// <summary>Procura de novo: o C# do NT sobe depois deste plugin e pode ser recarregado num assembly novo.</summary>
    internal void Discover()
    {
        loader = null;
        get = null;
        humanOf = null;
        infos = null;
        try
        {
            Assembly? nt = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetType("Neurotrauma.Initialization") is not null && assembly.GetType("Neurotrauma.NTHuman") is not null)
                    nt = assembly;
            if (nt is null)
            {
                Status = "o C# do Neurotrauma ainda não carregou";
                return;
            }

            var human = nt.GetType("Neurotrauma.NTHuman")!;
            var foundLoader = nt.GetType("Neurotrauma.Initialization")!.GetField("NTItemsLoader", PublicStatic)?.GetValue(null);
            var foundGet = foundLoader?.GetType().GetMethod("Get", [typeof(string)]);
            var foundHumanOf = human.GetMethod("getNTHumanFromCharacter", PublicStatic, [typeof(Character)]);
            // Construtor com Item e Limb do jogo: prova que o NT usa os mesmos tipos que nós.
            var foundInfos = nt.GetType("Neurotrauma.NTItems+ItemUpdateFunctionInfos")?.GetConstructor([typeof(Item), human, human, typeof(Limb)]);
            if (foundLoader is null || foundGet is null || foundHumanOf is null || foundInfos is null)
            {
                Status = "rotina dos botões do NT com forma inesperada";
                return;
            }
            if (foundGet.Invoke(foundLoader, [ProbeTool]) is not Delegate)
            {
                Status = "rotinas de cirurgia do NT ainda não registradas";
                return;
            }

            (loader, get, humanOf, infos) = (foundLoader, foundGet, foundHumanOf, foundInfos);
            Status = "pela rotina dos botões do NT";
        }
        catch (Exception ex)
        {
            Status = $"{ex.GetType().Name}: {ex.Message}";
            infos = null;
        }
    }

    internal void RetryIfUnavailable()
    {
        if (Available) return;
        Discover();
        if (Available) Log.Info("cirurgia", $"disponível {Status}");
    }

    /// <summary>Uma ação da ferramenta <paramref name="toolId"/> no local; <c>false</c> com o motivo se o NT a recusaria.</summary>
    internal bool UseKitTool(Character surgeon, Character patient, BodySite site, string toolId, out string? refusal)
    {
        var now = Timing.TotalTime;
        var limb = LimbMap.FindLimb(patient, site);
        refusal = !Available ? $"cirurgia indisponível ({Status})"
            : surgeon.IsDead || surgeon.IsIncapacitated ? "cirurgião incapaz"
            : patient.Removed || patient.IsDead ? "paciente ausente"
            : limb is null ? "membro ausente"
            : surgeon.Inventory?.FindItemByIdentifier(KitId.ToIdentifier(), recursive: true) is null ? "sem kit cirúrgico"
            : patient != surgeon && !surgeon.CanInteractWith(patient, Reach) ? "fora de alcance"
            : lastUse.TryGetValue(surgeon.ID, out var last) && now < last + MinIntervalSeconds ? TooSoon
            : null;
        if (refusal is not null) return false;
        try
        {
            if (get!.Invoke(loader, [toolId]) is not Delegate tool)
            {
                refusal = $"ferramenta {toolId} sem rotina no NT";
                return false;
            }
            var user = humanOf!.Invoke(null, [surgeon]);
            var target = humanOf.Invoke(null, [patient]);
            if (user is null || target is null)
            {
                refusal = "personagem fora do registro do NT";
                return false;
            }
            lastUse[surgeon.ID] = now;
            tool.DynamicInvoke(infos!.Invoke([null, user, target, limb]));
            return true;
        }
        catch (Exception ex)
        {
            // Falha dentro do NT ou forma mudada: desliga a cirurgia em vez de repetir o erro a cada etapa.
            var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
            Status = $"falhou ao usar {toolId}: {cause.GetType().Name}: {cause.Message}";
            infos = null;
            refusal = $"cirurgia indisponível ({Status})";
            Log.Warn("cirurgia", Status);
            return false;
        }
    }
}
