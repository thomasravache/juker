using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Admin;

/// <summary>A página "Ajustes" do painel (SPEC-0040).</summary>
internal sealed partial class SettingsScreen(IPage page) : PageObject(page)
{
    private const int TimeToRead = 500;

    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Ajustes", Exact = true, Level = 1 });

    public ILocator MaxPending => Page.GetByLabel("Músicas esperando por comanda", new() { Exact = true });

    /// <summary>A caixa que diz se o bar tem karaokê (SPEC-0055).</summary>
    public ILocator Karaoke => Page.GetByRole(AriaRole.Checkbox, new() { Name = "Modo karaokê", Exact = true });

    /// <summary>As caixas de "Gêneros que o bar toca", na ordem da página (SPEC-0057).</summary>
    public ILocator Genres => GenreBoxes(".+");

    public ILocator CurrentPassword => Page.GetByLabel("Senha atual", new() { Exact = true });

    public ILocator ShowPassword => Page.GetByLabel("Mostrar senha", new() { Exact = true });

    private ILocator Question => Page.GetByRole(AriaRole.Dialog);

    /// <summary>A caixa do gênero com este nome, que tem do lado quantas músicas dele há no catálogo.</summary>
    public ILocator Genre(string name) => GenreBoxes(name);

    /// <summary>Em quantas colunas as caixas dos gêneros aparecem.</summary>
    public Task<int> CountGenreColumnsAsync() => Genres.EvaluateAllAsync<int>(
        "boxes => new Set(boxes.map(box => Math.round(box.getBoundingClientRect().left))).size");

    /// <summary>Este texto, à vista.</summary>
    public ILocator Shown(string text) => Page.GetByText(text).Filter(new() { Visible = true });

    /// <summary>Envia o formulário das regras, pelo botão dele, e espera a página nova.</summary>
    public Task SaveAsync() => SendAsync(Page.Locator("form").Filter(new() { Has = MaxPending }).GetByRole(AriaRole.Button));

    /// <summary>Gera a senha nova, espera a página que a mostra e a devolve, sem pô-la em mensagem de falha.</summary>
    public async Task<string> ChangePasswordAsync(string current)
    {
        await CurrentPassword.FillAsync(current);
        await SendAsync(Button("Gerar senha nova"));
        var shown = NewPassword().Match(await Page.Locator("main").InnerTextAsync());
        shown.Success.Should().BeTrue("a página mostra a senha nova");
        return shown.Groups["password"].Value;
    }

    /// <summary>Segue o link "Voltar aos ajustes", da página que mostra a senha.</summary>
    public Task GoBackAsync() =>
        Page.ReplaceAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Voltar aos ajustes", Exact = true }).ClickAsync());

    /// <summary>Toca em "Desconectar a TV", lê a pergunta e confirma.</summary>
    public async Task DisconnectTvAsync()
    {
        await Page.WaitForFormsAsync();
        await Button("Desconectar a TV").ClickAsync();
        await Assertions.Expect(Question).ToContainTextAsync("A música para até alguém conectar uma TV de novo.");
        await Page.Clock.RunForAsync(TimeToRead);
        await Page.ReplaceAsync(() => Button("Desconectar a TV", Question).ClickAsync());
    }

    /// <summary>Quantos pixels a página passa da largura da janela.</summary>
    public Task<int> OverflowAsync() =>
        Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

    /// <summary>Cada botão, link, campo ou caixa com rótulo à vista com menos de 44×44 px.</summary>
    public Task<string[]> TooSmallAsync() => Page.EvaluateAsync<string[]>(
        """
        () => [...document.querySelectorAll('button, a[href], input:not([type="hidden"])')]
          .filter(element => element.checkVisibility())
          .map(element => ({ element, box: (element.type === 'checkbox' ? element.closest('label') ?? element : element).getBoundingClientRect() }))
          .filter(({ box }) => box.width < 44 || box.height < 44)
          .map(({ element, box }) => `${element.name || element.textContent.trim()}: ${box.width}×${box.height}`)
        """);

    private ILocator GenreBoxes(string name) => Page
        .GetByRole(AriaRole.Group, new() { Name = "Gêneros que o bar toca", Exact = true })
        .GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex($@"^{name} \(\d+\)$", RegexOptions.None, TimeSpan.FromSeconds(1)) });

    private ILocator Button(string name, ILocator? part = null) =>
        (part ?? Page.Locator("body")).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private async Task SendAsync(ILocator button)
    {
        await Page.WaitForFormsAsync();
        await Page.ReplaceAsync(() => button.ClickAsync());
    }

    [GeneratedRegex(
        @"Sua senha nova:\s*(?<password>[a-z2-9]{4}(-[a-z2-9]{4}){3})",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex NewPassword();
}
