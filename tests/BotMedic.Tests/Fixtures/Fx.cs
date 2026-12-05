using BotMedic.Core;
using BotMedic.Profiles.Neurotrauma;

namespace BotMedic.Tests;

/// <summary>Perfil do NT, o catálogo dele e (a partir da Task 10) médicos, itens e seleção para os testes.</summary>
public static class Fx
{
    public static readonly NeurotraumaProfile Profile = new();
    public static readonly Catalog Nt = Catalog.From(Profile.Packs);
}
