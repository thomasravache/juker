using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Admin;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Admin;

/// <summary>Uma noite da Ana no painel, no computador e no celular.</summary>
[Trait("Category", "E2E")]
public sealed class AdminNightTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-01")]
    public async Task Ana_conduz_a_noite_pelo_computador()
    {
        var bar = await AdminBar.CreateAsync(app);
        var page = await playwright.NewAdminPageAsync(mobile: false);
        var signIn = new SignInScreen(page);
        var now = new NowScreen(page);

        // Ela erra a senha uma vez e entra
        await signIn.OpenAsync(app.HostUrl);
        await playwright.AssertNoA11yViolationsAsync(page);
        await signIn.FillAsync(bar.UserName, "errada");
        await signIn.EnterAsync();
        await Expect(signIn.Error).ToContainTextAsync("Usuário ou senha inválidos.");
        await Expect(signIn.UserName).ToHaveValueAsync(bar.UserName);
        await Expect(signIn.Password).ToHaveValueAsync("");
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        await Expect(now.Shown("Nenhuma TV conectada.")).ToBeVisibleAsync();

        // A TV conecta e fala, e a página muda sozinha
        await bar.SpeakAsync();
        await now.WaitForNewsAsync();
        await Expect(now.Shown("TV ligada")).ToBeVisibleAsync();
        await Expect(now.NowPlaying).ToContainTextAsync(bar.House[0]);

        // Três comandas pedem, e a fila fica justa
        await bar.RequestAsync(7, 1);
        await bar.RequestAsync(12, 2);
        await bar.RequestAsync(12, 3);
        await bar.RequestAsync(30, 4);
        await now.WaitForNewsAsync();
        await Expect(now.Waiting).ToContainTextAsync([bar.P(1), bar.P(2), bar.P(4), bar.P(3)]);
        await now.ShouldNotHaveReloadedAsync();

        await ControlSongsAsync(bar, now);
        await BlockAsync(bar, now);
        await StartOverAsync(bar, now);
        await playwright.AssertNoA11yViolationsAsync(page);
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-02")]
    public async Task No_celular_ela_ve_a_senha_e_os_avisos_da_TV_mudam_sozinhos()
    {
        var bar = await AdminBar.CreateAsync(app);
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var signIn = new SignInScreen(page);
        var now = new NowScreen(page);

        // Ela confere a senha antes de entrar
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await Expect(signIn.Password).ToHaveAttributeAsync("type", "password");
        await signIn.ShowPassword.CheckAsync();
        await Expect(signIn.Password).ToHaveAttributeAsync("type", "text");
        await Expect(signIn.Password).ToHaveValueAsync(bar.Password);
        (await now.OverflowAsync()).Should().BeLessThanOrEqualTo(0);
        await signIn.EnterAsync();
        await Expect(now.Shown(bar.Name)).ToBeVisibleAsync();

        // O som bloqueado aparece sozinho, com um título comprido na fila
        await bar.RequestAsync(7, bar.LongTitle);
        await bar.SpeakAsync("soundBlocked");
        await now.WaitForNewsAsync();
        await Expect(now.Shown("A TV está sem som.")).ToBeVisibleAsync();
        await Expect(now.RowOf(bar.LongTitle)).ToBeVisibleAsync();
        (await now.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "nada passa da largura da tela");
        (await now.TooSmallAsync()).Should().BeEmpty();
        await playwright.AssertNoA11yViolationsAsync(page);

        // O título também cabe na pergunta e no aviso
        await now.AskAsync(now.Button("Não tocar mais aqui"), bar.LongTitle);
        (await now.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "a pergunta cabe na tela");
        await now.ConfirmAsync("Não tocar mais aqui");
        await Expect(now.Shown($"“{bar.LongTitle}” não toca mais aqui.")).ToBeVisibleAsync();
        (await now.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "o aviso cabe na tela");

        // Dois minutos sem a TV falar, e o aviso dá lugar à falta de sinal
        await app.Control.AdvanceClockAsync(TimeSpan.FromMinutes(2));
        await now.WaitForNewsAsync();
        await Expect(now.Shown("TV sem sinal há 2 min.")).ToBeVisibleAsync();
        await Expect(now.Shown("A TV está sem som.")).ToHaveCountAsync(0);
        await now.ShouldNotHaveReloadedAsync();

        await now.PressAsync(now.Button("Sair"));
        await Expect(signIn.Title).ToBeVisibleAsync();
    }

    /// <summary>P1 a P4 esperando: ela toca em quase todos os botões, e no fim toca P2, com P3 esperando.</summary>
    private static async Task ControlSongsAsync(AdminBar bar, NowScreen now)
    {
        // Pular, pausar, continuar e remover valem no primeiro toque
        await bar.SpeakAsync();
        await now.PressAsync(now.Button("Pular"));
        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(1));
        await now.PressAsync(now.Button("Pausar"));
        await Expect(now.Shown("Música pausada há 1 min.")).ToBeVisibleAsync();
        await now.PressAsync(now.Button("Continuar", now.NowPlaying));
        await Expect(now.Shown("Música pausada")).ToHaveCountAsync(0);
        await now.PressAsync(now.Button("Remover", now.RowOf(bar.P(4))));
        await Expect(now.Waiting).ToContainTextAsync([bar.P(2), bar.P(3)]);

        // Não tocar mais aqui, e Desfazer
        await bar.SpeakAsync();
        await now.AskAsync(now.Button("Não tocar mais aqui", now.NowPlaying), $"Tirar “{bar.P(1)}” do Juker neste bar?");
        await now.ConfirmAsync("Não tocar mais aqui");
        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(2));
        await Expect(now.Shown($"“{bar.P(1)}” não toca mais aqui.")).ToBeVisibleAsync();
        await now.PressAsync(now.Button("Desfazer"));
        await Expect(now.Shown("não toca mais aqui")).ToHaveCountAsync(0);
    }

    /// <summary>Ela para os pedidos, volta a receber e tira a comanda 12 da noite, por um momento.</summary>
    private static async Task BlockAsync(AdminBar bar, NowScreen now)
    {
        // Pausar os pedidos e voltar
        await now.PressAsync(now.Button("Pausar pedidos"));
        await Expect(now.Shown("Pedidos pausados.")).ToBeVisibleAsync();
        await now.PressAsync(now.Button("Voltar a receber pedidos"));
        await Expect(now.Button("Pausar pedidos")).ToBeVisibleAsync();

        // Bloquear a 12, que tem uma música tocando e outra esperando
        await now.AskAsync(now.Button("Bloquear comanda 12", now.NowPlaying), "Pediram por ela 2 aparelhos.");
        await now.ConfirmAsync("Bloquear comanda 12");
        await Expect(now.Queue).ToContainTextAsync("A fila está vazia");
        await Expect(now.Blocked).ToContainTextAsync("12");
        await bar.SpeakAsync();
        await now.WaitForNewsAsync();
        await Expect(now.NowPlaying).ToContainTextAsync("Playlist da casa");
        await now.PressAsync(now.Button("Desbloquear"));
        await Expect(now.Blocked).ToHaveCountAsync(0);
    }

    /// <summary>Ela desiste de bloquear pelo formulário e recomeça a fila.</summary>
    private static async Task StartOverAsync(AdminBar bar, NowScreen now)
    {
        // Pelo formulário, a pergunta leva o número digitado
        await now.BlockField.FillAsync("7");
        await now.BlockField.FillAsync("12");
        await now.AskAsync(now.Button("Bloquear"), "Bloquear a comanda 12 até o fim da noite?");
        await Expect(now.Question).Not.ToContainTextAsync("aparelho");
        await now.CancelAsync();

        // E também o número que o navegador devolveu ao recarregar
        await now.RestoreBlockFieldAsync("30");
        await now.AskAsync(now.Button("Bloquear"), "Bloquear a comanda 30 até o fim da noite?");
        await now.CancelAsync();
        await Expect(now.Blocked).ToHaveCountAsync(0);

        // Recomeçar tira o pedido e deixa a música da casa
        var playing = Regex.Match(await now.NowPlaying.InnerTextAsync(), "Casa [123]", RegexOptions.None, TimeSpan.FromSeconds(1)).Value;
        playing.Should().NotBeEmpty();
        await bar.RequestAsync(7, 4);
        await now.WaitForNewsAsync();
        await Expect(now.Waiting).ToContainTextAsync([bar.P(4)]);
        await now.AskAsync(now.Button("Recomeçar a fila"), "Tirar todos os pedidos e pedir o código da TV de novo a todos?");
        await now.ConfirmAsync("Recomeçar a fila");
        await Expect(now.Queue).ToContainTextAsync("A fila está vazia");
        await Expect(now.NowPlaying).ToContainTextAsync(playing);
    }
}
