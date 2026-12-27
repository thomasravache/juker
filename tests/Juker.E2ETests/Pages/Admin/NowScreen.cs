using AwesomeAssertions;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Admin;

/// <summary>A tela "Agora" do painel (SPEC-0023).</summary>
internal sealed class NowScreen(IPage page) : PageObject(page)
{
    private const int EveryMilliseconds = 3_000;
    private const int TimeToRead = 500;

    public ILocator NowPlaying => Section("Tocando agora");

    public ILocator Queue => Section("Fila");

    public ILocator Waiting => Queue.GetByRole(AriaRole.Listitem);

    /// <summary>As músicas que saíram pelos votos (SPEC-0019).</summary>
    public ILocator VotedOut => Section("Saíram pelos votos");

    public ILocator Blocked => Section("Comandas bloqueadas");

    public ILocator Question => Page.GetByRole(AriaRole.Dialog);

    public ILocator BlockField => Page.GetByLabel("Bloquear comanda nº", new() { Exact = true });

    /// <summary>O aviso de que o catálogo está sem conferência (SPEC-0038).</summary>
    public ILocator CatalogWarning =>
        Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "que o catálogo não é conferido no YouTube", Visible = true });

    /// <summary>O pedido desta música, na fila.</summary>
    public ILocator RowOf(string title) => Waiting.Filter(new() { HasText = title });

    /// <summary>Este texto, à vista.</summary>
    public ILocator Shown(string text) => Page.GetByText(text).Filter(new() { Visible = true });

    /// <summary>O botão com este nome, na página inteira ou só nesta parte dela.</summary>
    public ILocator Button(string name, ILocator? part = null)
    {
        var options = new LocatorGetByRoleOptions { Name = name, Exact = true };
        return (part ?? Page.Locator("body")).GetByRole(AriaRole.Button, options);
    }

    /// <summary>Os 4 números do código da TV que a tela mostra.</summary>
    public async Task<string> ReadTvCodeAsync() =>
        string.Concat((await Page.GetByText("Código da TV:").InnerTextAsync()).Where(char.IsAsciiDigit));

    /// <summary>Marca a página aberta e adianta o relógio do navegador até o trecho perguntar de novo.</summary>
    public async Task WaitForNewsAsync()
    {
        await Page.EvaluateAsync("() => { window.__mesmaPagina = true; }");
        await Page.Clock.RunForAsync(EveryMilliseconds);
    }

    /// <summary>A página é a que <see cref="WaitForNewsAsync"/> marcou: nada recarregou.</summary>
    public async Task ShouldNotHaveReloadedAsync() =>
        (await Page.EvaluateAsync<bool>("() => window.__mesmaPagina === true")).Should().BeTrue("a página muda sem recarregar");

    /// <summary>Toca num botão que vale no primeiro toque e espera a página nova.</summary>
    public async Task PressAsync(ILocator button)
    {
        await Page.WaitForFormsAsync();
        await ReplacePageAsync(() => button.ClickAsync());
    }

    /// <summary>Toca num botão que pergunta e confere a pergunta, que fica aberta e já aceita resposta.</summary>
    public async Task AskAsync(ILocator button, string question)
    {
        await Page.WaitForFormsAsync();
        await button.ClickAsync();
        await Assertions.Expect(Question).ToContainTextAsync(question);
        await Page.Clock.RunForAsync(TimeToRead);
    }

    /// <summary>Confirma a pergunta aberta, no botão com o nome da ação, e espera a página nova.</summary>
    public Task ConfirmAsync(string name) => ReplacePageAsync(() => Button(name, Question).ClickAsync());

    /// <summary>Segue o link "Resumo da noite", do alto da tela.</summary>
    public async Task<NightScreen> OpenNightAsync()
    {
        await ReplacePageAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "Resumo da noite", Exact = true }).ClickAsync());
        return new NightScreen(Page);
    }

    /// <summary>O link "Ajustes", do alto da tela (SPEC-0040).</summary>
    public ILocator SettingsLink => Page.GetByRole(AriaRole.Link, new() { Name = "Ajustes", Exact = true });

    public async Task<SettingsScreen> OpenSettingsAsync()
    {
        await Assertions.Expect(SettingsLink).ToBeVisibleAsync();
        await ReplacePageAsync(() => SettingsLink.ClickAsync());
        return new SettingsScreen(Page);
    }

    /// <summary>Volta para a tela sem responder à pergunta aberta.</summary>
    public async Task CancelAsync()
    {
        await Button("Cancelar", Question).ClickAsync();
        await Assertions.Expect(Question).ToHaveCountAsync(0);
    }

    /// <summary>Põe o número no campo como o navegador faz ao recarregar: sem avisar o script.</summary>
    public Task RestoreBlockFieldAsync(string comanda) =>
        BlockField.EvaluateAsync("(field, comanda) => { field.value = comanda; }", comanda);

    /// <summary>Quantos pixels a página, ou a pergunta aberta, passa da largura dela.</summary>
    public Task<int> OverflowAsync() => Page.EvaluateAsync<int>(
        """
        () => Math.max(...[document.documentElement, ...document.querySelectorAll('dialog[open]')]
          .map(element => element.scrollWidth - element.clientWidth))
        """);

    /// <summary>Cada botão ou link à vista com menos de 44×44 px e cada texto com letra menor que 14 px.</summary>
    public Task<string[]> TooSmallAsync() => Page.EvaluateAsync<string[]>(
        """
        () => {
          const targets = [...document.querySelectorAll('button, a[href]')]
            .filter(element => element.checkVisibility())
            .map(element => ({ element, box: element.getBoundingClientRect() }))
            .filter(({ box }) => box.width < 44 || box.height < 44)
            .map(({ element, box }) => `${element.textContent.trim()}: ${box.width}×${box.height}`);
          const texts = [...document.body.querySelectorAll('*')]
            .filter(element => element.checkVisibility() && [...element.childNodes].some(node => node.nodeType === 3 && node.data.trim()))
            .filter(element => parseFloat(getComputedStyle(element).fontSize) < 14)
            .map(element => `${element.textContent.trim()}: ${getComputedStyle(element).fontSize}`);
          return [...targets, ...texts];
        }
        """);

    private async Task ReplacePageAsync(Func<Task> action)
    {
        await Page.EvaluateAsync("() => { window.__antiga = true; }");
        await action();
        await Page.WaitForFunctionAsync("() => window.__antiga !== true && document.readyState === 'complete'");
    }

    private ILocator Section(string name) =>
        Page.Locator("section").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true }) });
}
