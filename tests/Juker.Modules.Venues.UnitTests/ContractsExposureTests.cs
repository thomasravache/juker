using System.Reflection;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

/// <summary>O que os cinco <c>.Contracts</c> deixam ver: código de sessão e chave de rede (SPEC-0032, seção 5).</summary>
[Trait("Category", "Unit")]
public sealed class ContractsExposureTests
{
    private static readonly Assembly[] Contracts =
    [
        typeof(IVenuesModule).Assembly,
        typeof(ISessionsModule).Assembly,
        typeof(ICatalogModule).Assembly,
        typeof(IQueueModule).Assembly,
        typeof(IPlaybackModule).Assembly,
    ];

    [Fact]
    [Trait("Spec", "SPEC-0032:UT-04")]
    public void Codigo_de_sessao_so_aparece_nas_tres_sessoes_recem_abertas()
    {
        // Dado os tipos públicos dos cinco .Contracts, quando as propriedades são inspecionadas
        var exposed = PropertiesNamedLike("Token");

        // Então só as três sessões têm Token (as identidades, que circulam pelas telas, não)
        exposed.Should().BeEquivalentTo("GuestSession.Token", "StaffSession.Token", "TvSession.Token");
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:UT-04")]
    public void Chave_de_rede_so_existe_como_entrada()
    {
        // Dado os tipos públicos dos cinco .Contracts, quando as propriedades e os parâmetros são inspecionados
        var properties = PropertiesNamedLike("Network");
        var parameters = PublicTypes()
            .Where(type => type.IsInterface)
            .SelectMany(type => type.GetMethods())
            .SelectMany(method => method.GetParameters()
                .Where(parameter => IsNamedLike(parameter.Name, "Network"))
                .Select(parameter => $"{method.DeclaringType!.Name}.{method.Name}({parameter.Name})"));

        // Então a rede só entra: na tentativa de entrada da comanda e no login da equipe
        properties.Should().BeEquivalentTo("EntryAttempt.Network");
        parameters.Should().BeEquivalentTo("IStaffAccounts.SignInAsync(network)");
    }

    private static IEnumerable<Type> PublicTypes() => Contracts.SelectMany(assembly => assembly.GetExportedTypes());

    private static List<string> PropertiesNamedLike(string name) =>
        PublicTypes()
            .SelectMany(type => type.GetProperties())
            .Where(property => IsNamedLike(property.Name, name))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .ToList();

    private static bool IsNamedLike(string? candidate, string name) =>
        candidate?.Contains(name, StringComparison.OrdinalIgnoreCase) == true;
}
