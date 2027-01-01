using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>A tela Buscar (SPEC-0024).</summary>
internal sealed class SearchScreen(IPage page) : GuestScreen(page)
{
    public ILocator Field => Page.GetByLabel("Buscar música ou artista", new() { Exact = true });

    public ILocator Songs => Page.GetByRole(AriaRole.Listitem).Filter(new() { Has = Page.Locator(".song") });

    /// <summary>A música com este título e este artista: o catálogo tem as dos outros bares.</summary>
    public ILocator SongOf(string title, string artist) => Songs.Filter(new() { HasText = title }).Filter(new() { HasText = artist });

    public ILocator RequestButton(string title, string artist) => Button("Pedir", SongOf(title, artist));

    /// <summary>O botão do fim da tela, que leva a busca para fora do catálogo (SPEC-0014).</summary>
    public ILocator SearchOutsideButton => Button("Não achou? Procurar no YouTube");

    /// <summary>O campo do fim da tela, onde se cola um link (SPEC-0046).</summary>
    public ILocator LinkField => Page.GetByLabel("Colar link do YouTube", new() { Exact = true });

    /// <summary>O botão que liga e desliga o Modo karaokê (SPEC-0017).</summary>
    public ILocator KaraokeMode => Page.GetByRole(AriaRole.Switch, new() { Name = "Modo karaokê" });

    /// <summary>O "Cantar esta" de um clipe, que o leitor de tela pode ouvir com o título junto.</summary>
    public ILocator SingButton(string title, string artist) =>
        SongOf(title, artist).GetByRole(AriaRole.Button).Filter(new() { HasText = "Cantar esta" });

    /// <summary>A linha embaixo do campo, com os gêneros que o bar escolheu (SPEC-0057).</summary>
    public ILocator VenueGenres => Page.GetByText("Este bar toca:");

    /// <summary>A linha do leitor de tela, com quantas músicas a busca trouxe (SPEC-0054). Quem vê a tela não a vê.</summary>
    public ILocator Summary => Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "música" });

    /// <summary>O aviso de que a lista não pôde mudar.</summary>
    public ILocator OfflineNotice => Shown("Sem conexão. Toque em Buscar para tentar de novo.");

    /// <summary>Volta para Buscar pela navegação de baixo.</summary>
    public Task OpenAsync() => OpenTabAsync("Buscar");

    /// <summary>Procura sem esperar: a busca não muda nada, e vale desde que a página abre.</summary>
    public async Task SearchAsync(string text)
    {
        await Field.FillAsync(text);
        await ReplacePageAsync(() => Button("Buscar").ClickAsync());
    }

    /// <summary>Apaga o campo e digita este texto, letra por letra, sem tocar em "Buscar": a lista muda sozinha.</summary>
    public async Task TypeAsync(string text)
    {
        await Field.ClearAsync();
        await TypeMoreAsync(text);
    }

    /// <summary>Digita mais isto no fim do campo.</summary>
    public Task TypeMoreAsync(string text) => Field.PressSequentiallyAsync(text);

    /// <summary>Toca no "Modo karaokê" e espera a página que vier.</summary>
    public Task SwitchKaraokeAsync() => SendAsync(KaraokeMode);

    /// <summary>Toca em "Cantar esta" neste clipe e espera a página que vier.</summary>
    public Task SingAsync(string title, string artist) => SendAsync(SingButton(title, artist));

    /// <summary>Leva a busca para fora do catálogo e espera a página que vier.</summary>
    public async Task<ExternalResultsScreen> SearchOutsideAsync()
    {
        await SendAsync(SearchOutsideButton);
        return new ExternalResultsScreen(Page);
    }

    /// <summary>Cola este link, toca em "Pedir pelo link" e espera a página que vier.</summary>
    public async Task RequestByLinkAsync(string link)
    {
        await LinkField.FillAsync(link);
        await SendAsync(Button("Pedir pelo link"));
    }

    /// <summary>Toca em "Pedir" nesta música e espera a página que vier.</summary>
    public Task RequestAsync(string title, string artist) => SendAsync(RequestButton(title, artist));

    /// <summary>Põe o dedo em "Pedir" nesta música, quando os formulários já valem, e não tira.</summary>
    public async Task PressRequestAsync(string title, string artist)
    {
        await Page.WaitForFormsAsync();
        await RequestButton(title, artist).HoverAsync();
        await Page.Mouse.DownAsync();
    }

    /// <summary>Tira o dedo de onde ele está e espera a página que vier.</summary>
    public Task ReleaseAsync() => ReplacePageAsync(() => Page.Mouse.UpAsync());
}
