using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>Conectar a TV com o usuário e a senha do painel, e nada da equipe ficar no computador dela.</summary>
[Trait("Category", "Integration")]
public sealed class ConnectTvTests(PostgresFixture db)
{
    private const string TvCookie = "juker-tv";
    private const string StaffCookie = "juker-equipe";

    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "vazou {Secret}");

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Senha_certa_conecta_esta_TV_desliga_a_anterior_e_nao_deixa_sessao_da_equipe()
    {
        // Dado uma TV já conectada
        await using var site = await TvSite.OpenAsync(db);
        var before = await site.ConnectAsync();
        using var browser = site.Browser().FromSite("same-origin", TvSite.Localhost);

        // Quando a Ana entra pela página da TV
        using var response = await browser.EnterAsync(TvSite.UserName, site.Password);

        // Então volta para /tv, só com o cookie da TV, que vale o ano inteiro e nenhum script lê
        var cookie = ShouldConnect(response);
        cookie.Expires.Should().Be(site.Factory.Time.GetUtcNow() + TimeSpan.FromDays(365));
        (cookie.HttpOnly, cookie.SameSite, cookie.Path.Value).Should().Be((true, SameSiteMode.Lax, "/"));

        // E o cookie abre a batida do bar dela, e a TV anterior foi desligada
        (await site.BeatAsync(cookie.Value.ToString()))!.Venue.Should().Be("Bar do Rock");
        (await site.BeatAsync(before.Token)).Should().BeNull();

        // E a sessão da equipe que abriu, pela rede da conexão, já acabou
        var attempt = site.Attempts.Should().ContainSingle().Subject;
        attempt.Network.Should().Be(NetworkKey.Of(TvSite.Network));
        attempt.IsAccepted.Should().BeTrue();
        (await site.Factory.FindSessionAsync(attempt.ReadToken())).Should().BeNull("o computador da TV não fica com a sessão da equipe");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Painel_aberto_no_mesmo_navegador_e_encerrado_e_o_cookie_dele_some()
    {
        // Dado o painel aberto neste navegador e também em outro
        await using var site = await TvSite.OpenAsync(db);
        var here = await site.Factory.OpenSessionAsync(TvSite.UserName, site.Password);
        var elsewhere = await site.Factory.OpenSessionAsync(TvSite.UserName, site.Password);
        using var browser = site.Browser().UseSession(AccessPolicies.Staff, here.Token);

        // Quando a TV é conectada por ele
        using var response = await browser.EnterAsync(TvSite.UserName, site.Password);

        // Então a sessão daqui acaba e o cookie dela é apagado; a do outro navegador continua
        ShouldConnect(response);
        var staff = response.SetCookies().Should().ContainSingle(cookie => cookie.Name == StaffCookie).Subject;
        staff.Value.Length.Should().Be(0);
        staff.Expires.Should().BeBefore(site.Factory.Time.GetUtcNow());
        (await site.Factory.FindSessionAsync(here.Token)).Should().BeNull();
        (await site.Factory.FindSessionAsync(site.Attempts[^1].ReadToken())).Should().BeNull();
        (await site.Factory.FindSessionAsync(elsewhere.Token)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Pagina_fechada_no_meio_da_conexao_nao_deixa_nenhuma_sessao_da_equipe_valendo()
    {
        // Dado o painel aberto neste navegador, e alguém que fecha a página assim que a TV conecta
        await using var site = await TvSite.OpenAsync(db);
        var here = await site.Factory.OpenSessionAsync(TvSite.UserName, site.Password);
        using var page = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        site.OnConnected = async request =>
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = request.Register(closed.SetResult);
            await page.CancelAsync();
            await closed.Task.WaitAsync(TestContext.Current.CancellationToken); // O servidor já sabe que ela fechou.
        };
        using var browser = site.Browser().UseSession(AccessPolicies.Staff, here.Token);

        // Quando ela entra e o servidor termina o que começou
        await browser.Awaiting(one => one.EnterUntilAsync(TvSite.UserName, site.Password, page.Token))
            .Should().ThrowAsync<OperationCanceledException>();
        await site.EnterEnd.First.WaitAsync(TestContext.Current.CancellationToken);

        // Então não vale mais nem a sessão que a conexão abriu nem a do painel
        (await site.Factory.FindSessionAsync(site.Attempts[^1].ReadToken())).Should().BeNull("a conexão a abriu");
        (await site.Factory.FindSessionAsync(here.Token)).Should().BeNull("o painel estava aberto no computador da TV");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Senha_errada_nao_encerra_o_painel_aberto()
    {
        await using var site = await TvSite.OpenAsync(db);
        var here = await site.Factory.OpenSessionAsync(TvSite.UserName, site.Password);
        using var browser = site.Browser().UseSession(AccessPolicies.Staff, here.Token);

        using var refused = await browser.EnterAsync(TvSite.UserName, TvSite.WrongPassword);

        await refused.ShouldRefuseAsync(HttpStatusCode.UnprocessableEntity, "Usuário ou senha inválidos.", TvSite.UserName);
        (await site.Factory.FindSessionAsync(here.Token)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Se_conectar_falha_a_sessao_da_equipe_acaba_do_mesmo_jeito()
    {
        await using var site = await TvSite.OpenAsync(db);
        var before = await site.ConnectAsync();
        site.IsConnectionBroken = true;
        using var browser = site.Browser();

        using var response = await browser.EnterAsync(TvSite.UserName, site.Password);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.SetCookies().Where(cookie => cookie.Value.Length > 0).Select(cookie => cookie.Name.ToString()).Should().BeEmpty();
        var attempt = site.Attempts.Should().ContainSingle().Subject;
        (await site.Factory.FindSessionAsync(attempt.ReadToken())).Should().BeNull();
        (await site.BeatAsync(before.Token)).Should().NotBeNull("nenhuma TV tomou o lugar dela");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Se_conectar_falha_com_a_senha_certa_o_painel_aberto_neste_navegador_tambem_e_encerrado()
    {
        // Dado o painel aberto neste navegador e também em outro
        await using var site = await TvSite.OpenAsync(db);
        var here = await site.Factory.OpenSessionAsync(TvSite.UserName, site.Password);
        var elsewhere = await site.Factory.OpenSessionAsync(TvSite.UserName, site.Password);
        site.IsConnectionBroken = true;
        using var browser = site.Browser().UseSession(AccessPolicies.Staff, here.Token);

        // Quando a senha é aceita e conectar a TV lança
        using var response = await browser.EnterAsync(TvSite.UserName, site.Password);

        // Então acabam a sessão que a conexão abriu e a do painel daqui; a do outro navegador continua
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await site.Factory.FindSessionAsync(site.Attempts[^1].ReadToken())).Should().BeNull("a conexão a abriu");
        (await site.Factory.FindSessionAsync(here.Token)).Should().BeNull("o computador da TV fica no salão");
        (await site.Factory.FindSessionAsync(elsewhere.Token)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-02")]
    public async Task Senha_e_codigos_nao_ficam_no_log()
    {
        // Dado um log que guarda tudo, em todos os níveis
        using var logs = new RecordingLoggerProvider();
        await using var site = await TvSite.OpenAsync(db, logs: logs);
        using var browser = site.Browser();

        // Quando uma entrada é recusada e outra conecta a TV, que abre a tela
        using (var refused = await browser.EnterAsync(TvSite.UserName, TvSite.WrongPassword))
        {
            refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        using var response = await browser.EnterAsync(TvSite.UserName, site.Password);
        var tv = ShouldConnect(response).Value.ToString();
        using (var page = await browser.UseSession(AccessPolicies.Tv, tv).OpenTvAsync())
        {
            await page.ShouldBeTheScreenAsync();
        }

        // Então nenhum segredo está nele, e a mesma busca acha cada um quando está lá
        string[] secrets = [site.Password, TvSite.WrongPassword, tv, site.Attempts[^1].ReadToken(), NetworkKey.Of(TvSite.Network)];
        Leaks().Should().Be(0);
        var logger = site.Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Juker.Teste");
        foreach (var secret in secrets)
        {
            LogLeak(logger, secret, null);
        }

        Leaks().Should().Be(secrets.Length);

        // Só a conta: a mensagem de um teste que falha também é um log.
        int Leaks() => logs.Records.Count(record => secrets.Any(secret => record.FullText.Contains(secret, StringComparison.Ordinal)));
    }

    /// <summary>303 para <c>/tv</c> com um cookie novo só, o da TV.</summary>
    private static SetCookieHeaderValue ShouldConnect(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.Should().Be("/tv");
        var written = response.SetCookies().Where(cookie => cookie.Value.Length > 0).ToList();
        written.Select(cookie => cookie.Name.ToString()).Should().Equal(TvCookie);
        return written[0];
    }
}
