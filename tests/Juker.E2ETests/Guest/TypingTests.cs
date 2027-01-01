using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>As músicas aparecem enquanto a pessoa digita, sem tocar em "Buscar" (SPEC-0054).</summary>
[Trait("Category", "E2E")]
public sealed class TypingTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Song = "Evidências";

    /// <summary>Aparece com "evi", e não com "evid" nem com "evidencias".</summary>
    private const string Other = "Amor Evitado";

    /// <summary>Quanto o texto sem resultado fica parado até contar, em milissegundos.</summary>
    private const int StoppedFor = 3_000;

    /// <summary>Quanto o relógio anda para a página, com o dedo num botão, decidir de novo várias vezes, em milissegundos.</summary>
    private const int DecidesAgain = 1_000;

    // O catálogo é um só para a execução inteira, e a busca traz só as 20 primeiras. Por isso os bares desta classe têm as mesmas três
    // músicas, e o título de uma e o artista põem todas antes das "Evidências" dos outros testes, que são da "Banda" de cada um.
    private static readonly string Artist = $"Acústicos {RandomNumberGenerator.GetString(Letters, 10)}";
    private static readonly string[] Sheet =
        ["titulo;artista;tipo;youtube;duracao;casa", Line(Song, "clipe"), Line(Song, "karaoke"), Line(Other, "clipe")];

    private readonly string _slug = RandomNumberGenerator.GetString(Letters, 10);

    /// <summary>Os testes que dependem do navegador rodam também no motor do Safari, o do iPhone.</summary>
    public static TheoryData<BrowserKind> Browsers => [BrowserKind.Chromium, BrowserKind.WebKit];

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0054:E2E-01")]
    public async Task Digita_ve_a_lista_mudar_troca_para_karaoke_e_pede(BrowserKind browser)
    {
        // Dado a comanda 12 em Buscar, com o teste segurando a resposta de "evi"
        var code = await CreateBarAsync();
        var page = await playwright.NewGuestPageAsync(browser);
        var (search, queue) = (new SearchScreen(page), new QueueScreen(page));
        await EnterAsync(page, code);
        var held = new ConcurrentQueue<IRoute>();
        var cancelled = new ConcurrentQueue<string?>();
        page.RequestFailed += (_, request) => cancelled.Enqueue(TextOf(request.Url));
        await page.RouteAsync(url => TextOf(url) is "evi", held.Enqueue);
        var pages = await page.EvaluateAsync<int>("() => history.length");

        // Quando ela digita "evid" sem tocar no botão, então a lista muda, com o foco no campo e o texto no endereço
        await search.TypeAsync("evid");
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(0);
        await Expect(search.Field).ToBeFocusedAsync();
        await Expect(search.Field).ToHaveValueAsync("evid");
        await Expect(page).ToHaveURLAsync(AddressOf("evid"));
        (await page.EvaluateAsync<int>("() => history.length")).Should().Be(pages, "digitar não cria entradas para o Voltar");

        // E o leitor de tela ouve quantas são, e a tela trocada continua acessível
        await Expect(search.Summary).ToHaveTextAsync(new Regex(@"^\s*\d+ músicas?\s*$", RegexOptions.None, TimeSpan.FromSeconds(1)));
        await playwright.AssertNoA11yViolationsAsync(page);

        // Quando a resposta de "evi" fica presa e ela termina de digitar, então a lista é a de "evidencias"
        await search.TypeAsync("evi");
        await Waiting.UntilAsync("a página pergunta por \"evi\"", () => Task.FromResult(!held.IsEmpty));
        await search.TypeMoreAsync("dencias");
        await Expect(page).ToHaveURLAsync(AddressOf("evidencias"));
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);

        // E a pergunta de "evi" foi cancelada: a resposta dela, solta agora, não muda nada
        await Waiting.UntilAsync("a pergunta nova cancela a anterior", () => Task.FromResult(cancelled.Contains("evi", StringComparer.Ordinal)));
        foreach (var route in held)
        {
            await route.ContinueAsync();
        }

        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(0);
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.OfflineNotice).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(AddressOf("evidencias"));

        // Quando toca em "Modo karaokê" sem ter buscado, então é a mesma busca, só com a versão karaokê
        await search.SwitchKaraokeAsync();
        await Expect(search.KaraokeMode).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(search.Field).ToHaveValueAsync("evidencias");
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(1);
        await Expect(search.SongOf(Song, Artist)).ToContainTextAsync("Karaokê");
        await Expect(search.Songs.GetByText("Clipe", new() { Exact = true })).ToHaveCountAsync(0);

        // E pedir continua igual
        await search.RequestAsync(Song, Artist);
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:E2E-01")]
    public async Task So_o_texto_sem_resultado_que_fica_parado_3_s_e_contado_e_uma_vez()
    {
        // Dado a comanda 12 em Buscar, com cada pergunta da página e cada resposta anotadas
        var code = await CreateBarAsync();
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var search = new SearchScreen(page);
        await EnterAsync(page, code);
        var asked = new ConcurrentQueue<string>();
        var answered = new ConcurrentQueue<string>();
        page.Request += (_, request) => asked.Enqueue(request.Url);
        page.Response += (_, response) => answered.Enqueue(response.Url);

        // Quando a lista tem músicas e o texto fica parado, então nada é contado
        await search.TypeAsync("evid");
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await StopAsync(page);
        asked.Should().Contain(url => TextOf(url) == "evid").And.NotContain(url => IsStopped(url));

        // Quando o texto não acha nada e fica parado, então a página pergunta de novo, dizendo isso
        var text = RandomNumberGenerator.GetString("bcdfghjklmnpqrstvwxz", 14);
        await search.TypeAsync(text);
        await Expect(search.Shown($"Não achamos “{text}” no catálogo do bar.")).ToBeVisibleAsync();
        await Expect(search.Summary).ToHaveTextAsync("Nenhuma música");
        await page.Clock.RunForAsync(StoppedFor);
        await Waiting.UntilAsync("o texto parado é contado", () => Task.FromResult(answered.Any(IsStopped)));

        // E, parado por mais tempo, não pergunta outra vez
        await StopAsync(page);
        asked.Where(IsStopped).Select(TextOf).Should().Equal(text);
        await Expect(search.Shown($"Não achamos “{text}” no catálogo do bar.")).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0054:E2E-01")]
    public async Task Modo_karaoke_leva_o_texto_digitado_mesmo_antes_de_a_lista_dele_chegar(BrowserKind browser)
    {
        // Dado a lista de "evi" na tela, com o teste segurando a resposta de "evidencias"
        var page = await playwright.NewGuestPageAsync(browser);
        var search = await SearchEviAsync(page);
        var held = await HoldAsync(page, "evidencias");
        await search.TypeMoreAsync("dencias");
        await Waiting.UntilAsync("a página pergunta por \"evidencias\"", () => Task.FromResult(!held.IsEmpty));

        // Quando ela toca em "Modo karaokê", então a página que abre é a de "evidencias", só com a versão karaokê
        await search.SwitchKaraokeAsync();
        await Expect(search.KaraokeMode).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(search.Field).ToHaveValueAsync("evidencias");
        await Expect(page).ToHaveURLAsync(AddressOf("evidencias"));
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(1);
        await Expect(search.SongOf(Song, Artist)).ToContainTextAsync("Karaokê");
    }

    // Já passava quando foi escrito: prende a lista parada debaixo do dedo.
    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0054:E2E-01")]
    public async Task Com_o_dedo_em_Pedir_a_lista_nao_muda_e_a_musica_pedida_e_a_que_estava_ali(BrowserKind browser)
    {
        // Dado a lista de "evi" na tela, com o teste segurando a resposta de "evidencias", que não tem "Amor Evitado"
        var page = await playwright.NewGuestPageAsync(browser);
        var (search, queue) = (await SearchEviAsync(page), new QueueScreen(page));
        var held = await HoldAsync(page, "evidencias");
        var arrived = new ConcurrentQueue<string?>();
        page.RequestFinished += (_, request) => arrived.Enqueue(TextOf(request.Url));
        await search.TypeMoreAsync("dencias");
        await Waiting.UntilAsync("a página pergunta por \"evidencias\"", () => Task.FromResult(!held.IsEmpty));

        // Quando a resposta chega com o dedo em "Pedir" de "Amor Evitado", então a lista não muda
        await search.PressRequestAsync(Other, Artist);
        foreach (var route in held)
        {
            await route.ContinueAsync();
        }

        await Waiting.UntilAsync("a resposta chega", () => Task.FromResult(arrived.Contains("evidencias", StringComparer.Ordinal)));
        await page.Clock.RunForAsync(DecidesAgain);
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(1);
        await Expect(page).ToHaveURLAsync(AddressOf("evi"));

        // Quando ela solta o dedo, então pede a música que estava debaixo dele
        await search.ReleaseAsync();
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
        await Expect(queue.Mine).ToContainTextAsync(Other);
    }

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0054:E2E-02")]
    public async Task Sem_conexao_a_lista_fica_com_um_aviso_que_some_quando_a_rede_volta(BrowserKind browser)
    {
        // Dado a comanda 12 em Buscar com a lista de "evi" na tela
        var code = await CreateBarAsync();
        var page = await playwright.NewGuestPageAsync(browser);
        var search = new SearchScreen(page);
        await EnterAsync(page, code);
        await search.TypeAsync("evi");
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(1);
        await Expect(search.OfflineNotice).ToHaveCountAsync(0);

        // Quando a rede cai e ela digita, então vê o aviso e a lista que já estava ali
        await page.Context.SetOfflineAsync(true);
        await search.TypeMoreAsync("dencias");
        await Expect(search.OfflineNotice).ToBeVisibleAsync();
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(1);
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.Field).ToBeFocusedAsync();
        await playwright.AssertNoA11yViolationsAsync(page);

        // Quando a rede volta e ela digita de novo, então a lista muda e o aviso some
        await page.Context.SetOfflineAsync(false);
        await search.TypeAsync("evidencia");
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(0);
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.OfflineNotice).ToHaveCountAsync(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:E2E-02")]
    public async Task A_pagina_de_login_do_Wi_Fi_no_lugar_da_lista_vale_como_sem_conexao()
    {
        // Dado a lista de "evi" na tela e um Wi-Fi que passa a responder 200 com a página de login dele
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var search = await SearchEviAsync(page);
        await page.RouteAsync(url => TextOf(url) is "evidencias", route => route.FulfillAsync(new()
        {
            ContentType = "text/html; charset=utf-8",
            Body = "<!DOCTYPE html><html><body><h1>Entrar no Wi-Fi</h1><form><button>Conectar</button></form></body></html>",
        }));

        // Quando ela digita, então vê o aviso e a lista que já estava ali
        await search.TypeMoreAsync("dencias");
        await Expect(search.OfflineNotice).ToBeVisibleAsync();
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(1);
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.Shown("Entrar no Wi-Fi")).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(AddressOf("evi"));

        // Quando a resposta seguinte é a do bar, então a lista muda e o aviso some
        await search.TypeAsync("evidencia");
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(0);
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.OfflineNotice).ToHaveCountAsync(0);
    }

    // Já passava quando foi escrito: prende a saída de quem ficou sem sessão.
    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0054:E2E-02")]
    public async Task Quem_digita_depois_que_a_sessao_acabou_vai_para_a_entrada(BrowserKind browser)
    {
        // Dado a lista de "evi" na tela de um celular que perdeu a sessão da comanda
        var page = await playwright.NewGuestPageAsync(browser);
        var search = await SearchEviAsync(page);
        await page.Context.ClearCookiesAsync();

        // Quando ela digita, então a entrada do bar abre
        await search.TypeMoreAsync("dencias");
        await Expect(new EntryScreen(page).Title).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/b/{_slug}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
    }

    // Já passava antes da SPEC-0054: prende o que não pode mudar para quem está sem JavaScript.
    [Fact]
    [Trait("Spec", "SPEC-0054:E2E-02")]
    public async Task Sem_JavaScript_o_botao_Buscar_funciona_como_antes()
    {
        // Dado o mesmo navegador com o JavaScript desligado
        var code = await CreateBarAsync();
        var browser = (await playwright.NewGuestPageAsync(BrowserKind.Chromium)).Context.Browser!;
        await using var context = await browser.NewContextAsync(new()
        {
            JavaScriptEnabled = false,
            ViewportSize = new() { Width = 390, Height = 844 },
        });
        var page = await context.NewPageAsync();
        var (entry, search) = (new EntryScreen(page), new SearchScreen(page));
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{_slug}"), realClock: true);
        await entry.FillAsync("12", code);
        await entry.EnterButton.ClickAsync();

        // Quando ela digita "evidencias" e toca em "Buscar", então vê "Evidências"
        await search.Field.FillAsync("evidencias");
        await search.Button("Buscar").ClickAsync();
        await Expect(page).ToHaveURLAsync(AddressOf("evidencias"));
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        await Expect(search.OfflineNotice).ToHaveCountAsync(0);
    }

    /// <summary>O texto de uma pergunta feita ao digitar, ou nulo se o endereço é outro.</summary>
    private static string? TextOf(string url) => new Uri(url) is var address && address.AbsolutePath.EndsWith("/buscar/trecho", StringComparison.Ordinal)
        ? QueryHelpers.ParseQuery(address.Query).GetValueOrDefault("q").ToString()
        : null;

    /// <summary>Se é a pergunta que diz que o texto ficou parado.</summary>
    private static bool IsStopped(string url) => TextOf(url) is not null && url.Contains("parou=1", StringComparison.Ordinal);

    // Em passos: a pergunta que um deles dispara sai antes do seguinte. São menos que os 10 s em que a página desiste da resposta.
    private static async Task StopAsync(IPage page)
    {
        for (var time = 0; time < 3 * StoppedFor; time += StoppedFor)
        {
            await page.Clock.RunForAsync(StoppedFor);
        }
    }

    private Regex AddressOf(string text) => new($@"/b/{_slug}/buscar\?q={text}$", RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>Segura cada pergunta por este texto, até o teste soltar.</summary>
    private static async Task<ConcurrentQueue<IRoute>> HoldAsync(IPage page, string text)
    {
        var held = new ConcurrentQueue<IRoute>();
        await page.RouteAsync(url => string.Equals(TextOf(url), text, StringComparison.Ordinal), held.Enqueue);
        return held;
    }

    /// <summary>A comanda 12 em Buscar, num bar novo, com a lista de "evi" na tela: as três músicas.</summary>
    private async Task<SearchScreen> SearchEviAsync(IPage page)
    {
        var search = new SearchScreen(page);
        await EnterAsync(page, await CreateBarAsync());
        await search.TypeAsync("evi");
        await Expect(page).ToHaveURLAsync(AddressOf("evi"));
        await Expect(search.SongOf(Other, Artist)).ToHaveCountAsync(1);
        await Expect(search.SongOf(Song, Artist)).ToHaveCountAsync(2);
        return search;
    }

    private async Task EnterAsync(IPage page, string code)
    {
        var entry = new EntryScreen(page);
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{_slug}"));
        await entry.FillAsync("12", code);
        await entry.EnterAsync();
        await Expect(new SearchScreen(page).Field).ToBeVisibleAsync();
    }

    /// <summary>Um bar sem playlist da casa, com "Evidências" nas duas versões. Devolve o código da TV.</summary>
    private async Task<string> CreateBarAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await RunAsync(["venue", "--slug", _slug, "--name", $"Bar {_slug}", "--comandas", "1-300"]);
        await RunAsync(["import-catalog", "--file", "-", "--venue", _slug], string.Join('\n', Sheet));
        var tv = await app.Control.ConnectTvAsync(_slug, ct);
        return (await tv.SyncAsync(new TvBeat(), ct)).Code;
    }

    private static string Line(string title, string kind) => $"{title};{Artist};{kind};{RandomNumberGenerator.GetString(Letters, 11)};3:00;";

    private async Task RunAsync(string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
    }
}
