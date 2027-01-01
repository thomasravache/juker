using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>As opções <c>--genres</c> e <c>--external-any-genre</c> do comando <c>venue</c> (SPEC-0057, seção 6).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0057:IT-04")]
public sealed class GenresOptionTests(PostgresFixture db)
{
    private const string GenresError =
        "--genres aceita todos ou rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel e blues-jazz.";

    private const string AnyGenreError = "--external-any-genre aceita sim ou nao.";
    private const string Chosen = "  Gêneros: Rock, Blues e jazz";
    private const Genres RockAndBlues = Genres.Rock | Genres.BluesJazz;

    [Fact]
    public async Task O_bar_nasce_tocando_de_tudo_e_o_comando_muda_os_generos_sem_mexer_em_outra_regra_nem_em_outro_bar()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado dois bares criados sem as opções
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        var before = await factory.GetRulesAsync(rock.Id);
        (before.Genres, before.ExternalSongsOfAnyGenre).Should().Be((Genres.None, false));
        var other = await factory.GetRulesAsync(samba.Id);

        // Quando o comando escolhe dois gêneros, então a resposta e a leitura seguinte já dizem, e o resto fica como estava
        LinesOf(await factory.RunOkAsync("venue", "--slug", "rock", "--genres", "rock,blues-jazz"))
            .Should().Equal(Chosen, "  YouTube de qualquer gênero: não");
        (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { Genres = RockAndBlues });

        // E a outra opção muda só a regra dela
        LinesOf(await factory.RunOkAsync("venue", "--slug", "rock", "--external-any-genre", "sim"))
            .Should().Equal(Chosen, "  YouTube de qualquer gênero: sim");
        (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { Genres = RockAndBlues, ExternalSongsOfAnyGenre = true });

        // E o comando sem as duas deixa tudo como está
        LinesOf(await factory.RunOkAsync("venue", "--slug", "rock", "--comandas", "1-400"))
            .Should().Equal(Chosen, "  YouTube de qualquer gênero: sim");
        (await factory.GetRulesAsync(rock.Id)).Should()
            .Be(before with { ComandaMax = 400, Genres = RockAndBlues, ExternalSongsOfAnyGenre = true });

        // Quando ele desfaz as duas, então o bar volta a tocar de tudo
        LinesOf(await factory.RunOkAsync("venue", "--slug", "rock", "--genres", "todos", "--external-any-genre", "nao"))
            .Should().Equal("  Gêneros: todos");
        (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { ComandaMax = 400 });
        (await factory.GetRulesAsync(samba.Id)).Should().Be(other);
    }

    [Fact]
    public async Task Outro_valor_e_recusado_com_o_texto_da_opcao_sem_mudar_nada()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.RunOkAsync("venue", "--slug", "rock", "--genres", "rock,blues-jazz", "--external-any-genre", "sim");
        var before = await factory.GetRulesAsync(rock.Id);

        // Vazio não é "todos": quem errou a opção não pode abrir o bar para tudo sem saber
        foreach (var genres in new[] { "roque", "rock,roque", "" })
        {
            (await factory.RunRefusedAsync("venue", "--slug", "rock", "--comandas", "1-400", "--genres", genres))
                .Should().Be(GenresError, "--genres foi \"{0}\"", genres);
        }

        foreach (var any in new[] { "talvez", "" })
        {
            (await factory.RunRefusedAsync("venue", "--slug", "rock", "--comandas", "1-400", "--external-any-genre", any))
                .Should().Be(AnyGenreError, "--external-any-genre foi \"{0}\"", any);
        }

        (await factory.GetRulesAsync(rock.Id)).Should().Be(before);
    }

    [Fact]
    public async Task Bar_criado_ja_com_os_generos_fica_com_eles()
    {
        await using var factory = new JukerApiFactory(db);

        var output = await factory.RunOkAsync(
            "venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300", "--genres", "blues-jazz,rock", "--external-any-genre", "sim");

        LinesOf(output).Should().Equal(Chosen, "  YouTube de qualquer gênero: sim");
        var rules = await factory.GetRulesAsync((await factory.FindVenueAsync("rock"))!.Id);
        (rules.Genres, rules.ExternalSongsOfAnyGenre).Should().Be((RockAndBlues, true));
    }

    /// <summary>As linhas da saída que falam dos gêneros, na ordem dela.</summary>
    private static IEnumerable<string> LinesOf(string output) =>
        output.Split('\n').Where(line => line.Contains("Gêneros: ", StringComparison.Ordinal) || line.Contains("gênero: ", StringComparison.Ordinal));
}
