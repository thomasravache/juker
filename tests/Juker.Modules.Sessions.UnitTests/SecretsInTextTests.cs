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
    private const string Pass = "jabuticaba";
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

    [Fact]
    public void A_sessao_do_cliente_nao_mostra_o_codigo()
    {
        var guest = new GuestIdentity(Venue, new DateOnly(2026, 12, 29), 12, Guid.Empty);
        var session = new GuestSession(guest, Code, DateTimeOffset.UnixEpoch);

        using var both = new AssertionScope();
        ShouldNotShow(session, Code);
        (session.Guest, session.Token, session.ExpiresAt).Should().Be((guest, Code, DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void O_codigo_da_TV_nao_mostra_o_codigo_nem_o_passe()
    {
        var pin = new VenuePin(Code, Pass, DateTimeOffset.UnixEpoch);

        using var both = new AssertionScope();
        ShouldNotShow(pin, Code, Pass);
        (pin.Code, pin.Pass, pin.ExpiresAt).Should().Be((Code, Pass, DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void A_tentativa_de_entrar_nao_mostra_o_codigo_nem_a_rede()
    {
        var attempt = new EntryAttempt(Venue, 12, Code, Guid.Empty, Network);

        using var both = new AssertionScope();
        ShouldNotShow(attempt, Code, Network);
        (attempt.Venue, attempt.Comanda, attempt.Code, attempt.DeviceId, attempt.Network).Should().Be((Venue, 12, Code, Guid.Empty, Network));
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
