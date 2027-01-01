using AwesomeAssertions;
using Juker.Modules.Venues.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Features.ListStaff;
using Juker.Modules.Venues.Features.SaveStaff;
using Juker.Modules.Venues.Features.SaveVenue;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

/// <summary>Os quatro exemplos da seção 6 da SPEC-0011, linha por linha, com a do karaokê (SPEC-0055) e a dos gêneros (SPEC-0057).</summary>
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
    [Trait("Spec", "SPEC-0057:UT-03")]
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
              Gêneros: todos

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
    [Trait("Spec", "SPEC-0057:UT-03")]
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
              Gêneros: todos

            Link do cliente: https://juker.exemplo/b/rock
            Equipe: ana (Ana), beto (Beto)
            """);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:UT-02")]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Bar_sem_karaoke()
    {
        var rules = new VenueRules { ComandaMin = 1, ComandaMax = 300, Karaoke = false };

        var output = CommandOutput.Venue(VenueOutcome.Shown, Rock, rules, [], Site);

        // Depois dela só vem a dos gêneros, a última das regras
        output.Should().Contain("\n  Votos contra que tiram a música da fila: 5\n  Modo karaokê: desligado\n  Gêneros: todos\n\nLink do cliente:");
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Bar_que_escolheu_generos()
    {
        var rules = new VenueRules { ComandaMin = 1, ComandaMax = 300, Genres = Genres.BluesJazz | Genres.Rock };

        // Os nomes são os da tela, na ordem da lista. Com gênero, a saída também diz se o bar aceita o YouTube assim mesmo
        CommandOutput.Venue(VenueOutcome.Shown, Rock, rules, [], Site).Should().Contain(
            "\n  Modo karaokê: ligado\n  Gêneros: Rock, Blues e jazz\n  YouTube de qualquer gênero: não\n\nLink do cliente:");
        CommandOutput.Venue(VenueOutcome.Shown, Rock, rules with { ExternalSongsOfAnyGenre = true }, [], Site).Should().Contain(
            "\n  Modo karaokê: ligado\n  Gêneros: Rock, Blues e jazz\n  YouTube de qualquer gênero: sim\n\nLink do cliente:");
    }

    // A caixa marcada não muda nada num bar que toca de tudo: a saída não fala dela.
    [Fact]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Bar_de_todos_os_generos_nao_fala_do_YouTube_de_qualquer_genero()
    {
        var rules = new VenueRules { ComandaMin = 1, ComandaMax = 300, ExternalSongsOfAnyGenre = true };

        var output = CommandOutput.Venue(VenueOutcome.Shown, Rock, rules, [], Site);

        output.Should().Contain("\n  Gêneros: todos\n\nLink do cliente:").And.NotContain("de qualquer gênero");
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
