using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web;

[Trait("Category", "Integration")]
public sealed partial class HomePageTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0007:IT-01")]
    public async Task Pagina_inicial_abre_sem_sessao_e_so_usa_o_proprio_site()
    {
        // Dado o host em Testing, quando / é aberta sem sessão
        await using var factory = new JukerApiFactory(db);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        // Então responde a página, em português e com a frase
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
        var page = await response.ReadPageAsync();
        page.Should().StartWithEquivalentOf("<!DOCTYPE html>");
        page.Should().MatchRegex("<html[^>]*\\blang=\"pt-BR\"").And.Contain("<title>Juker</title>");
        page.Should().Contain("Uma música de cada comanda por rodada. Ninguém paga para passar na frente.");

        // E deixa dar zoom
        var viewport = Viewport().Matches(page).Should().ContainSingle().Which.Value;
        viewport.Should().Contain("width=device-width").And.NotContainAny("user-scalable", "maximum-scale");

        // E não aponta para nenhum outro site
        OtherSite().Matches(page).Select(match => match.Value).Should().BeEmpty();
    }

    [GeneratedRegex("<meta\\b[^>]*name=\"viewport\"[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Viewport();

    // Só atributo que o navegador abre: o xmlns de um SVG também parece endereço.
    [GeneratedRegex("\\b(?:src|srcset|href|action|content)=\"\\s*(?:https?:)?//[^\"]*\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OtherSite();
}
