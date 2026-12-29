using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>A tela Fila (SPEC-0024).</summary>
internal sealed class QueueScreen(IPage page) : GuestScreen(page)
{
    private const int EveryMilliseconds = 4_000;
    private const int TimeToRead = 500;

    // O elemento que tem o rótulo, que só o leitor de tela lê, e o saldo.
    private static readonly Regex ScoreText = new(@"^\s*Votos:\s*[+−]?\d+\s*$", RegexOptions.None, TimeSpan.FromSeconds(1));

    public ILocator NowPlaying => Section("Tocando agora");

    public ILocator Mine => Section("Suas músicas");

    /// <summary>O <c>li</c> de cada música de "Próximas", na ordem.</summary>
    public ILocator Next => Section("Próximas").GetByRole(AriaRole.Listitem);

    public ILocator Question => Page.GetByRole(AriaRole.Dialog);

    /// <summary>Vai para a Fila pela navegação de baixo.</summary>
    public Task OpenAsync() => OpenTabAsync("Fila");

    /// <summary>A música com este título em "Próximas".</summary>
    public ILocator NextOf(string title) => Next.Filter(new() { HasText = title });

    /// <summary>O botão pelo nome que o leitor de tela diz.</summary>
    public ILocator LikeButton(string title) => Button($"Curtir “{title}”");

    public ILocator DislikeButton(string title) => Button($"Não curtir “{title}”");

    /// <summary>Confere que "Curtir", o saldo e "Não curtir" ficam numa linha só, nesta ordem, embaixo do título.</summary>
    public async Task ShouldVoteInOneLineAsync(string title)
    {
        var row = NextOf(title);
        var text = await BoxOfAsync(row.GetByText(title, new() { Exact = true }));
        LocatorBoundingBoxResult[] line =
        [
            await BoxOfAsync(LikeButton(title)),
            await BoxOfAsync(row.GetByText(ScoreText)),
            await BoxOfAsync(DislikeButton(title)),
        ];

        var width = Page.ViewportSize!.Width;
        line.Should().AllSatisfy(box =>
        {
            box.Y.Should().BeGreaterThanOrEqualTo(text.Y + text.Height, "em {0} px, os votos ficam embaixo do título", width);
            (box.Y + (box.Height / 2)).Should().BeApproximately(line[0].Y + (line[0].Height / 2), 2, "em {0} px, é uma linha só", width);
        });
        line[0].X.Should().BeGreaterThanOrEqualTo(0);
        line[1].X.Should().BeGreaterThanOrEqualTo(line[0].X + line[0].Width, "o saldo vem depois de Curtir");
        line[2].X.Should().BeGreaterThanOrEqualTo(line[1].X + line[1].Width, "Não curtir vem depois do saldo");
        (line[2].X + line[2].Width).Should().BeLessThanOrEqualTo(width, "em {0} px, tudo cabe na tela", width);
        foreach (var button in new[] { LikeButton(title), DislikeButton(title) })
        {
            (await CountLinesAsync(button)).Should().Be(1, "em {0} px, o texto do botão não quebra", width);
        }
    }

    /// <summary>Toca em "Curtir" nesta música e espera a Fila de novo.</summary>
    public Task LikeAsync(string title) => SendAsync(LikeButton(title));

    public Task DislikeAsync(string title) => SendAsync(DislikeButton(title));

    /// <summary>Marca a página aberta e adianta o relógio do navegador até o trecho perguntar de novo.</summary>
    public async Task WaitForNewsAsync()
    {
        await Page.EvaluateAsync("() => { window.__mesmaPagina = true; }");
        await Page.Clock.RunForAsync(EveryMilliseconds);
    }

    /// <summary>
    /// O mesmo, com o relógio que <see cref="GuestClock.StopClockAsync"/> parou, e espera a resposta entrar no lugar do trecho que
    /// está na página.
    /// </summary>
    public async Task WaitForSwapAsync()
    {
        await Page.EvaluateAsync("() => { window.__trecho = document.querySelector('.live-content').firstElementChild; }");
        await WaitForNewsAsync();
        await Page.WaitForFunctionAsync("() => !window.__trecho.isConnected");
    }

    /// <summary>A página é a que <see cref="WaitForNewsAsync"/> marcou: nada recarregou.</summary>
    public async Task ShouldNotHaveReloadedAsync() =>
        (await Page.EvaluateAsync<bool>("() => window.__mesmaPagina === true")).Should().BeTrue("a página muda sem recarregar");

    /// <summary>Toca em "Remover" e confere a pergunta, que fica aberta e já aceita resposta.</summary>
    public async Task AskToRemoveAsync(string title)
    {
        await Page.WaitForFormsAsync();
        await Button("Remover", Mine).ClickAsync();
        await Assertions.Expect(Question).ToContainTextAsync($"Tirar “{title}” da fila?");
        await Page.Clock.RunForAsync(TimeToRead);
    }

    public async Task CancelAsync()
    {
        await Button("Cancelar", Question).ClickAsync();
        await Assertions.Expect(Question).ToHaveCountAsync(0);
    }

    public Task ConfirmAsync() => ReplacePageAsync(() => Button("Remover", Question).ClickAsync());

    public Task LeaveAsync() => SendAsync(Button("Sair"));

    private static async Task<LocatorBoundingBoxResult> BoxOfAsync(ILocator element) => (await element.BoundingBoxAsync())!;

    private static Task<int> CountLinesAsync(ILocator button) => button.EvaluateAsync<int>(
        """
        button => {
          const text = document.createRange();
          text.selectNodeContents(button);
          return new Set([...text.getClientRects()].filter(box => box.width > 0).map(box => Math.round(box.top))).size;
        }
        """);

    /// <summary>Rola até o fim e diz quantos pixels do crédito a navegação fixa cobre.</summary>
    public Task<double> CoveredByNavigationAsync() => Page.EvaluateAsync<double>(
        """
        () => {
          scrollTo(0, document.documentElement.scrollHeight);
          const texts = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, node =>
            node.data.includes('Vídeos do YouTube') ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP);
          const credit = texts.nextNode().parentElement.getBoundingClientRect();
          const navigation = document.querySelector('nav').getBoundingClientRect();
          if (Math.abs(navigation.bottom - innerHeight) > 1) {
            throw new Error(`A navegação não está embaixo: acaba em ${navigation.bottom}, e a janela em ${innerHeight}.`);
          }
          return Math.max(0, credit.bottom - navigation.top);
        }
        """);
}
