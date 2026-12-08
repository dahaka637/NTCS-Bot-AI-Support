namespace NtcsBotAi.Core;

/// <summary>Estado geral do paciente. A simple physics é do socorrista (<c>MedicProfile</c>), não do paciente.</summary>
/// <param name="Conscious">Consciência do jogo base agora.</param>
/// <param name="RecentlyIncapacitated">Incapacitado agora ou há poucos segundos: tolera a consciência que oscila (ex.: na fibrilação
/// depois da RCP), para quem precisa da janela física e não do instante.</param>
/// <param name="InUnsafeHull">O compartimento do paciente é perigoso para quem está deitado nele (o critério de assegurar).</param>
/// <param name="SuitWithoutAir">Traje de mergulho sem oxigênio.</param>
public readonly record struct Vitals(bool Alive, bool Conscious, float Oxygen, bool OutsideSub, bool InUnsafeHull, bool RecentlyIncapacitated = false,
    bool SuitWithoutAir = false);
