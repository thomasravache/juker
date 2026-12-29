using System.Net;
using AwesomeAssertions;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>O que <c>GET /tv</c> mostra a cada navegador, e o <c>GET /tv/entrar</c>, que só leva a ela.</summary>
[Trait("Category", "Integration")]
public sealed class OpenTvTests(PostgresFixture db)
{
    private const string PublicUrl = "https://juker.exemplo";
    private const string WithAddress = "Abra juker.exemplo/tv. Pelo número, o YouTube não toca.";
    private const string WithoutAddress = "Abra esta página pelo endereço do Juker, não pelo número.";

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-01")]
    public async Task So_a_TV_que_ainda_vale_abre_a_tela()
    {
        // Dado uma TV conectada e depois trocada por outra
        await using var site = await TvSite.OpenAsync(db);
        var old = await site.ConnectAsync();
        var current = await site.ConnectAsync();

        // Quando /tv abre sem cookie, com o da antiga e com o da nova
        using var stranger = site.Browser();
        using (var page = await stranger.OpenTvAsync())
        {
            await page.ShouldAskToConnectAsync();
        }

        using var replaced = site.Browser().UseSession(AccessPolicies.Tv, old.Token);
        using (var page = await replaced.OpenTvAsync())
        {
            await page.ShouldAskToConnectAsync();
        }

        using var connected = site.Browser().UseSession(AccessPolicies.Tv, current.Token);
        using (var page = await connected.OpenTvAsync())
        {
            await page.ShouldBeTheScreenAsync();
        }

        // E o código da TV não vai escrito na página, e abrir /tv não troca a TV
        using (var page = await connected.OpenTvAsync())
        {
            (await page.ReadPageAsync()).Contains(current.Token, StringComparison.Ordinal).Should().BeFalse("nenhum script precisa do código da TV");
        }

        (await site.BeatAsync(current.Token)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0052:IT-02")]
    public async Task O_endereco_de_conectar_aberto_por_GET_so_leva_a_tela_da_TV()
    {
        // Dado um navegador sem sessão e outro com a TV conectada
        await using var site = await TvSite.OpenAsync(db);
        var tv = await site.ConnectAsync();
        using var stranger = site.Browser();
        using var connected = site.Browser().UseSession(AccessPolicies.Tv, tv.Token);

        // Quando os dois abrem o endereço que fica depois de uma senha errada, sozinho e com a senha certa no link
        foreach (var browser in new[] { stranger, connected })
        {
            foreach (var address in new[] { "/tv/entrar", $"/tv/entrar?usuario={TvSite.UserName}&senha={site.Password}" })
            {
                using var response = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

                // Então vão para /tv, sem cookie novo
                response.StatusCode.Should().Be(HttpStatusCode.SeeOther);
                response.Headers.Location!.OriginalString.Should().Be("/tv");
                response.SetCookies().Select(cookie => cookie.Name.ToString()).Should().BeEmpty();
            }
        }

        // E nenhuma senha é conferida, e a TV continua conectada
        site.Attempts.Should().BeEmpty();
        using var page = await connected.OpenTvAsync();
        await page.ShouldBeTheScreenAsync();
        (await site.BeatAsync(tv.Token)).Should().NotBeNull();
    }

    [Theory]
    [InlineData("192.168.0.10")]
    [InlineData("192.168.0.10:8080")]
    [InlineData("127.0.0.1")]
    [InlineData("[::1]")]
    [InlineData("[2001:db8::7]:8080")]
    [Trait("Spec", "SPEC-0021:IT-01")]
    public async Task Por_numero_de_IP_so_vem_o_texto_mesmo_com_a_TV_conectada(string host)
    {
        foreach (var (publicUrl, text) in new[] { (PublicUrl, WithAddress), (null, WithoutAddress) })
        {
            await using var site = await TvSite.OpenAsync(db, publicUrl);
            var tv = await site.ConnectAsync();

            // Em HTTPS o cookie é lido; em HTTP, fora de localhost, não
            foreach (var scheme in new[] { "http", "https" })
            {
                using var byNumber = site.Browser($"{scheme}://{host}").UseSession(AccessPolicies.Tv, tv.Token);
                using var page = await byNumber.OpenTvAsync();
                await page.ShouldOnlySayAsync(HttpStatusCode.OK, text);
            }
        }
    }

    [Theory]
    [InlineData("http://localhost")]
    [InlineData("http://localhost:5000")]
    [InlineData("https://juker.exemplo")]
    [InlineData("https://192.168.0.10.exemplo")]
    [Trait("Spec", "SPEC-0021:IT-01")]
    public async Task Pelo_nome_vem_o_formulario(string address)
    {
        await using var site = await TvSite.OpenAsync(db, PublicUrl);
        using var browser = site.Browser(address);
        using var page = await browser.OpenTvAsync();
        await page.ShouldAskToConnectAsync();
    }
}
