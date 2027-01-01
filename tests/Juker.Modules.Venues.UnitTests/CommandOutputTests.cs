using AwesomeAssertions;
using Juker.Modules.Venues.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Features.ListStaff;
using Juker.Modules.Venues.Features.SaveStaff;
using Juker.Modules.Venues.Features.SaveVenue;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

/// <summary>Os quatro exemplos da seção 6 da SPEC-0011, linha por linha, com a do karaokê (SPEC-0055).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0011:UT-04")]
public sealed class CommandOutputTests
{
    private const string Site = "https://juker.exemplo";

    private static readonly VenueInfo Rock = new(new VenueId(Guid.NewGuid()), "rock", "Bar do Rock");
    private static readonly StaffLine Ana = new("ana", "Ana");
    private static readonly StaffLine Beto = new("beto", "Beto");

    [Fact]
    [Trait("Spec", "SPEC-0055:UT-02")]
    public void Bar_criado()
    {
        var output = CommandOutput.Venue(VenueOutcome.Created, Rock, new VenueRules { ComandaMin = 1, ComandaMax = 300 }, [], Site);

        output.Should().Be(
            """
            Bar criado: Bar do Rock (rock)

            Regras da noite
              Comandas: 1 a 300
              Músicas esperando por comanda: 3
              Duração máxima do vídeo: 10 min
              Espera para repetir uma música: 60 min
              Virada da noite: 06:00
              Buscas no YouTube por comanda: 5
              Votos contra que tiram a música da fila: 5
              Modo karaokê: ligado

            Link do cliente: https://juker.exemplo/b/rock
            Equipe: ninguém ainda
            """);
    }

    [Fact]
    public void Usuario_criado()
    {
        var output = CommandOutput.Staff(StaffOutcome.Created, Rock, Ana, "k7mq-w3xe-9hdt-pz5v", Site);

        output.Should().Be(
            """
            Usuário criado: ana (Ana)
            Bar: Bar do Rock (rock)
            Senha: k7mq-w3xe-9hdt-pz5v
            Painel: https://juker.exemplo/admin/entrar

            Guarde a senha agora: ela não aparece de novo.
            """);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:UT-02")]
    public void Bar_alterado()
    {
        var rules = new VenueRules { ComandaMin = 1, ComandaMax = 400, NightCutoff = new TimeOnly(5, 0) };

        var output = CommandOutput.Venue(VenueOutcome.Changed, Rock, rules, [Ana, Beto], Site);

        output.Should().Be(
            """
            Bar alterado: Bar do Rock (rock)

            Regras da noite
              Comandas: 1 a 400
              Músicas esperando por comanda: 3
              Duração máxima do vídeo: 10 min
              Espera para repetir uma música: 60 min
              Virada da noite: 05:00
              Buscas no YouTube por comanda: 5
              Votos contra que tiram a música da fila: 5
              Modo karaokê: ligado

            Link do cliente: https://juker.exemplo/b/rock
            Equipe: ana (Ana), beto (Beto)
            """);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:UT-02")]
    public void Bar_sem_karaoke()
    {
        var rules = new VenueRules { ComandaMin = 1, ComandaMax = 300, Karaoke = false };

        var output = CommandOutput.Venue(VenueOutcome.Shown, Rock, rules, [], Site);

        // É a última das regras
        output.Should().Contain("\n  Votos contra que tiram a música da fila: 5\n  Modo karaokê: desligado\n\nLink do cliente:");
    }

    [Fact]
    public void Senha_nova()
    {
        var output = CommandOutput.Staff(StaffOutcome.PasswordChanged, Rock, Ana, "r4yb-8ncg-u6fa-s2jk", Site);

        output.Should().Be(
            """
            Senha nova: ana (Ana)
            Bar: Bar do Rock (rock)
            Senha: r4yb-8ncg-u6fa-s2jk
            Painel: https://juker.exemplo/admin/entrar

            Guarde a senha agora: ela não aparece de novo.
            Quem estava no painel com esse usuário precisa entrar de novo.
            """);
    }
}
