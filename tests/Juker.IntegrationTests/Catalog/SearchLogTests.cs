using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SearchLogTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0015:IT-05")]
    public async Task So_a_busca_que_nao_achou_nada_vai_para_o_log_com_o_bar_e_o_texto()
    {
        // Dado o Bar do Rock com "Evidências" só em clipe
        using var log = new SearchLog();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;"));

        // Quando os cinco textos são procurados
        (await factory.SearchAsync(rock, "wando")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "evidencias", karaokeOnly: true)).Should().BeEmpty();
        (await factory.SearchTitlesAsync(rock, "evidencias")).Should().Equal("Evidências");
        (await factory.SearchAsync(rock, "a")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "!!")).Should().BeEmpty();

        // Então só as duas primeiras deixaram uma linha, cada uma com o bar e o texto
        log.Lines.Should().HaveCount(2);
        log.Lines.Should().AllSatisfy(line =>
        {
            line.Level.Should().Be(LogLevel.Information);
            line.Text.Should().ContainAny(rock.Id.Value.ToString(), rock.Slug);
        });
        var (plain, karaoke) = (log.Lines[0].Text, log.Lines[1].Text);
        plain.Should().Contain("wando");
        karaoke.Should().Contain("evidencias");

        // E a de só karaokê diz isso: tirando o texto procurado, as duas linhas ainda são diferentes
        karaoke.Replace("evidencias", "wando", StringComparison.Ordinal).Should().NotBe(plain);
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:IT-05")]
    public async Task O_texto_vai_para_o_log_numa_linha_so_e_sem_o_que_passa_do_limite()
    {
        using var log = new SearchLog();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando o texto tem quebras de linha e passa dos 80 caracteres, com um emoji bem no corte
        var filler = new string('x', 68);
        (await factory.SearchAsync(rock, $"wando\r\n\u2028\u001b\n{filler}y\U0001F3B5cauda")).Should().BeEmpty();

        // Então sai uma linha só, com o que vale para a busca
        var line = log.Lines.Should().ContainSingle().Subject.Text;
        line.Should().EndWith($"wando     {filler}y").And.NotContainAny("\r", "\n", "\u2028", "\u001b", "cauda");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:CH-01")]
    public async Task A_busca_responde_o_mesmo_e_a_que_nao_achou_nada_continua_no_log()
    {
        // Dado o Bar do Rock com "Evidências"
        using var log = new SearchLog();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;"));

        // Quando três textos são procurados, então vêm a música, vazio e vazio
        (await factory.SearchTitlesAsync(rock, "evidencias")).Should().Equal("Evidências");
        (await factory.SearchAsync(rock, "zzzz")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "z")).Should().BeEmpty();

        // E só o que tinha palavra e não achou nada deixou uma linha
        log.Lines.Should().ContainSingle().Which.Text.Should().EndWith("zzzz");
    }
}
