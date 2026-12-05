namespace BotMedic.Profiles.Neurotrauma;

/// <summary>IDs de afflictions e itens do Neurotrauma CS usados pelo perfil (03 e pesquisa/02). Nunca string solta nos pacotes.</summary>
public static class NtIds
{
    // Afflictions
    public const string Bleeding = "bleeding";
    public const string ArterialCut = "arterialcut";
    public const string Tourniqueted = "tourniqueted";
    public const string BluntTrauma = "blunttrauma";
    public const string Bandaged = "bandaged";
    public const string SuturedWound = "suturedw";
    public const string InternalDamage = "internaldamage";
    public const string GunshotWound = "gunshotwound";
    public const string Lacerations = "lacerations";
    public const string BiteWounds = "bitewounds";
    public const string ExplosionDamage = "explosiondamage";

    // Itens
    public const string Tourniquet = "tourniquet";
    public const string AntiBleeding1 = "antibleeding1";
    public const string AntiBleeding2 = "antibleeding2";
    public const string AntiBleeding3 = "antibleeding3";
    public const string Suture = "suture";
    public const string AntiBloodLoss2 = "antibloodloss2";

    /// <summary>Prefixo das bolsas de sangue tipadas: bloodpack{o|a|b|ab}_{positive|negative}.</summary>
    public const string BloodPackPrefix = "bloodpack";

    // Condições do perfil
    public const string ArrestCondition = "cardiac_arrest";
}
