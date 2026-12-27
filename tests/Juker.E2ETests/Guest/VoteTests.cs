using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>O salão vota pelo celular: a curtida adianta uma música, e cinco votos contra tiram outra.</summary>
[Trait("Category", "E2E")]
public sealed class VoteTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const int Height = 844;

    private readonly string _slug = RandomNumberGenerator.GetString(Letters, 10);

    private string Playing => $"Tocando {_slug}";

    private string OfSeven => $"Rejeitada {_slug}";

    // 80 letras sem espaço: o título mais difícil de caber em 320 px.
    private string OfNine => $"Querida{string.Concat(Enumerable.Repeat(_slug, 8))}"[..80];

    [Fact]
    [Trait("Spec", "SPEC-0019:E2E-01")]
    public async Task Curtir_adianta_a_musica_e_o_quinto_voto_contra_a_tira()
    {
        // Dado um bar com o limite padrão, a 12 tocando, a 7 e a 9 esperando, nesta ordem, e a 12 e a 7 com a Fila aberta
        var code = await PrepareAsync();
        var (page, twelve) = await EnterAsync(12, code);
        var (_, seven) = await EnterAsync(7, code);
        await Expect(twelve.Next).ToHaveCountAsync(2);
        await Expect(twelve.Next.First).ToContainTextAsync(OfSeven);

        // Quando a 12 curte a música da 9, então ela passa para a frente, com o saldo e o botão apertado
        await Expect(twelve.LikeButton(OfNine)).ToHaveAttributeAsync("aria-pressed", "false");
        await twelve.LikeAsync(OfNine);
        await Expect(twelve.Next.First).ToContainTextAsync(OfNine);
        await Expect(twelve.Next.First).ToContainTextAsync("1ª");
        await Expect(twelve.Next.First).ToContainTextAsync(new Regex(@"\+1(?!\d)", RegexOptions.None, TimeSpan.FromSeconds(1)));
        await Expect(twelve.LikeButton(OfNine)).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(twelve.DislikeButton(OfNine)).ToHaveAttributeAsync("aria-pressed", "false");
        await ShouldFitAsync(page, twelve);

        // Quando a 9, a 3, a 4 e a 5 não curtem a da 7, então ela ainda espera
        foreach (var comanda in new[] { 9, 3, 4, 5 })
        {
            await (await EnterAsync(comanda, code)).Queue.DislikeAsync(OfSeven);
        }

        await seven.WaitForNewsAsync();
        await Expect(seven.NextOf(OfSeven)).ToContainTextAsync("−4");

        // Quando a 12 também não curte, então ela some da fila, e o celular da 7 diz por quê, sem recarregar
        await twelve.DislikeAsync(OfSeven);
        await Expect(twelve.Next).ToHaveCountAsync(1);
        await Expect(twelve.NextOf(OfSeven)).ToHaveCountAsync(0);
        await seven.WaitForNewsAsync();
        await Expect(seven.Shown("Saiu pelos votos do salão.")).ToBeVisibleAsync();
        await Expect(seven.NextOf(OfSeven)).ToHaveCountAsync(0);
        await seven.ShouldNotHaveReloadedAsync();
    }

    // O bar pelos comandos, sem playlist da casa, e os três pedidos. Devolve os 4 números da TV.
    private async Task<string> PrepareAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await RunAsync(["venue", "--slug", _slug, "--name", $"Bar {_slug}", "--comandas", "1-300"]);
        string[] titles = [Playing, OfSeven, OfNine];
        var songs = titles.Select(title => $"{title};Banda {_slug};clipe;{RandomNumberGenerator.GetString(Letters, 11)};3:00;");
        await RunAsync(["import-catalog", "--file", "-", "--venue", _slug], string.Join('\n', songs.Prepend("titulo;artista;tipo;youtube;duracao;casa")));

        var tv = await app.Control.ConnectTvAsync(_slug, ct);
        await app.Control.AddRequestAsync(_slug, 12, Playing, ct);
        var answer = await tv.SyncAsync(new TvBeat(), ct);
        answer.Now!.Title.Should().Be(Playing);
        await app.Control.AddRequestAsync(_slug, 7, OfSeven, ct);
        await app.Control.AddRequestAsync(_slug, 9, OfNine, ct);
        return answer.Code;
    }

    // Um celular só desta comanda, que entra pela tela e abre a Fila.
    private async Task<(IPage Page, QueueScreen Queue)> EnterAsync(int comanda, string code)
    {
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var entry = new EntryScreen(page);
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{_slug}"));
        await entry.FillAsync($"{comanda}", code);
        await entry.EnterAsync();
        var queue = new QueueScreen(page);
        await queue.OpenAsync();
        return (page, queue);
    }

    private async Task RunAsync(string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
    }

    /// <summary>O axe não acha nada e, de 320 a 430 px, nada passa da largura e dá para tocar em todo botão.</summary>
    private async Task ShouldFitAsync(IPage page, QueueScreen screen)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        foreach (var width in new[] { 320, 390, 430 })
        {
            await page.SetViewportSizeAsync(width, Height);
            (await screen.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "a tela cabe em {0} px", width);
            (await screen.TooSmallAsync()).Should().BeEmpty("em {0} px dá para tocar em tudo", width);
            await screen.ShouldVoteInOneLineAsync(OfNine);
            await screen.ShouldVoteInOneLineAsync(OfSeven);
        }

        await page.SetViewportSizeAsync(390, Height);
    }
}
