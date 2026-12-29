using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Sessions.Domain;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Sessions.UnitTests;

/// <summary>O texto de um tipo pode ir parar num log: código, passe e rede não aparecem nele, e continuam nas propriedades (SPEC-0051).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0051:UT-01")]
public sealed class SecretsInTextTests
{
    // Palavras à toa, que não são segredo de ninguém.
    private const string Code = "abacaxi";
    private const string Network = "pitanga";

    private static readonly VenueId Venue = new(Guid.Empty);

    [Fact]
    public void Entrar_nao_mostra_o_codigo_nem_a_rede()
    {
        var attempt = new EntryAttempt(Venue, 12, Code, Guid.Empty, Network);

        // O comando é interno do módulo: só dá para criá-lo pelo nome.
        var type = typeof(TvPin).Assembly.GetType("Juker.Modules.Sessions.Features.Enter.EnterCommand", throwOnError: true)!;
        var command = Activator.CreateInstance(type, attempt)!;

        using var both = new AssertionScope();
        ShouldNotShow(command, Code, Network);
        type.GetProperty("Attempt")!.GetValue(command).Should().BeSameAs(attempt);
    }

    private static void ShouldNotShow(object value, params string[] secrets)
    {
        var text = value.ToString()!;

        foreach (var secret in secrets)
        {
            text.Contains(secret, StringComparison.Ordinal).Should().BeFalse("{0} não aparece no texto de {1}", secret, value.GetType().Name);
        }
    }
}
