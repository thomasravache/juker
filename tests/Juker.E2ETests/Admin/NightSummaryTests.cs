using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Admin;

/// <summary>A Ana lê no celular o que a noite deu.</summary>
[Trait("Category", "E2E")]
public sealed partial class NightSummaryTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string First = "Modinha do Resumo";
    private const string Second = "Valsa do Resumo";
    private const string Placed = "Pedido feito! É a 1ª da fila.";

    // O texto mais comprido que a busca guarda, na letra mais larga e sem espaço onde quebrar a linha
    private static readonly string Longest = new('w', 80);

    // O título e o artista mais largos, também com 80 letras: o nome do bar no começo, porque o catálogo é um só
    private static string LongestTitle(string slug) => slug.PadRight(80, 'm');

    private static string LongestArtist(string slug) => slug.PadRight(80, 'w');

    [Fact]
    [Trait("Spec", "SPEC-0039:E2E-01")]
    public async Task Ana_ve_no_celular_o_que_a_comanda_pediu_e_o_que_nao_achou()
    {
        // Dado um bar sem playlist da casa, às 20h: de manhã, o resumo abriria na noite que acabou
        var ct = TestContext.Current.CancellationToken;
        await app.Control.AdvanceClockToAsync(new TimeOnly(20, 0));
        var slug = RandomNumberGenerator.GetString(Letters, 10);
        var password = await CreateBarAsync(slug);
        var tv = await app.Control.ConnectTvAsync(slug, ct);
        var code = (await tv.SyncAsync(new TvBeat(), ct)).Code;

        // E a comanda 12, que procura o que não há, ouve a modinha e, 30 s depois, a valsa
        var phone = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, search, queue) = (new EntryScreen(phone), new SearchScreen(phone), new QueueScreen(phone));
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{slug}"));
        await entry.FillAsync("12", code);
        await entry.EnterAsync();
        await search.SearchAsync("zzzz");
        await Expect(search.Songs).ToHaveCountAsync(0);
        await search.SearchAsync(Longest);
        await Expect(search.Songs).ToHaveCountAsync(0);
        await RequestAndPlayAsync(First);
        await app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(30));
        await RequestAndPlayAsync(Second);

        // Quando a Ana entra no painel pelo celular e toca em "Resumo da noite"
        var (page, night) = await OpenNightAsync(slug, password);

        // Então cada número está ao lado do nome dele
        await Expect(night.Title).ToBeVisibleAsync();
        await Expect(night.ValueOf("Comandas que entraram")).ToHaveTextAsync("1");
        await Expect(night.ValueOf("Comandas que pediram")).ToHaveTextAsync("1 (100% das que entraram)");
        await Expect(night.ValueOf("Pedidos")).ToHaveTextAsync("2");
        await Expect(night.ValueOf("Tocadas")).ToHaveTextAsync("2");
        await Expect(night.ValueOf("Maior silêncio")).ToHaveTextAsync(SomeTime());
        await Expect(night.TopSongs).ToContainTextAsync([First, Second]);
        await Expect(night.Misses).ToContainTextAsync([Longest, "zzzz"]);

        // E, com a música de nome mais comprido também na lista, a página cabe nas duas larguras
        await RequestAsync(LongestTitle(slug), LongestArtist(slug));
        await page.ReloadAsync();
        await ShouldFitAsync(page, night, LongestArtist(slug));

        async Task RequestAsync(string title, string artist)
        {
            await search.OpenAsync();
            await search.SearchAsync(title);
            await search.RequestAsync(title, artist);
            await Expect(queue.Shown(Placed)).ToBeVisibleAsync();
        }

        async Task RequestAndPlayAsync(string title)
        {
            await RequestAsync(title, ArtistOf(slug));
            var playing = (await tv.SyncAsync(new TvBeat(), ct)).Now;
            playing.Should().NotBeNull("a fila tem o pedido dela");
            playing.Title.Should().Be(title);

            // Antes de 5 s o servidor ignora o fim
            await app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(5));
            (await tv.SyncAsync(new TvBeat(playing.RequestId, "ended"), ct)).Now.Should().BeNull();
        }
    }

    private async Task<(IPage Page, NightScreen Night)> OpenNightAsync(string slug, string password)
    {
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync($"ana-{slug}", password);
        await signIn.EnterAsync();
        var now = new NowScreen(page);
        await Expect(now.Shown($"Bar {slug}")).ToBeVisibleAsync();
        return (page, await now.OpenNightAsync());
    }

    /// <summary>O axe não acha nada, e a página cabe no celular, numa coluna, e no computador, em duas.</summary>
    private async Task ShouldFitAsync(IPage page, NightScreen night, string longestArtist)
    {
        await Expect(night.TopSongs).ToContainTextAsync([First, Second, longestArtist]);
        await playwright.AssertNoA11yViolationsAsync(page);
        var onPhone = (Overflow: await night.OverflowAsync(), Columns: await night.ColumnsAsync());
        await page.SetViewportSizeAsync(1280, 800);
        var onComputer = (Overflow: await night.OverflowAsync(), Columns: await night.ColumnsAsync());

        // As duas larguras juntas: a que não cabe não esconde a outra
        using var bothWidths = new AssertionScope();
        onPhone.Overflow.Should().BeLessThanOrEqualTo(0, "a página cabe no celular");
        onPhone.Columns.Should().Be(1);
        onComputer.Overflow.Should().BeLessThanOrEqualTo(0, "a página cabe no computador");
        onComputer.Columns.Should().Be(2);
    }

    /// <summary>Cria o bar, as três músicas e a Ana, e devolve a senha dela.</summary>
    private async Task<string> CreateBarAsync(string slug)
    {
        await RunAsync(["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300"]);
        await RunAsync(
            ["import-catalog", "--file", "-", "--venue", slug],
            string.Join('\n', "titulo;artista;tipo;youtube;duracao;casa", Line(First, ArtistOf(slug)), Line(Second, ArtistOf(slug)), Line(LongestTitle(slug), LongestArtist(slug))));
        var staff = await RunAsync(["staff", "--venue", slug, "--user", $"ana-{slug}", "--name", "Ana"]);
        var password = PasswordLine().Match(staff).Groups["password"].Value;
        password.Should().NotBeEmpty("o comando staff mostra a senha gerada");
        return password;

        static string Line(string title, string artist) => $"{title};{artist};clipe;{RandomNumberGenerator.GetString(Letters, 11)};3:00;";
    }

    private static string ArtistOf(string slug) => $"Banda {slug}";

    private async Task<string> RunAsync(string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
        return result.Output;
    }

    [GeneratedRegex(@"^Senha: (?<password>\S+)", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex PasswordLine();

    // O Playwright leva a expressão para o navegador e só aceita as opções que existem lá.
    [GeneratedRegex(@"^\s*\d+ (?:s|min)\b", RegexOptions.None, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex SomeTime();
}
