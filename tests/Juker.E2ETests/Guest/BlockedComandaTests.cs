using Juker.E2ETests.Admin;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>A comanda bloqueada com a Fila aberta toca em "Sair" e lê o motivo uma vez só, também depois de o trecho mudar (SPEC-0052).</summary>
[Trait("Category", "E2E")]
public sealed class BlockedComandaTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Blocked =
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.";

    [Fact]
    [Trait("Spec", "SPEC-0052:E2E-01")]
    public async Task Tocar_em_Sair_mostra_o_motivo_uma_vez_so_e_assim_ele_fica()
    {
        // Dado a Ana no painel e a comanda 12 com a Fila aberta, num celular em que o tempo só anda quando o teste manda
        var bar = await AdminBar.CreateAsync(app);
        await bar.SpeakAsync();
        var panel = await playwright.NewAdminPageAsync(mobile: false);
        var (signIn, now) = (new SignInScreen(panel), new NowScreen(panel));
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, queue) = (new EntryScreen(page), new QueueScreen(page));
        await entry.OpenAsync(new Uri(app.HostUrl, bar.Path));
        await entry.FillAsync("12", await now.ReadTvCodeAsync());
        await entry.EnterAsync();
        await queue.OpenAsync();
        await GuestClock.StopClockAsync(page);
        await Expect(queue.Shown("0 de 3 esperando")).ToBeVisibleAsync();

        // Quando a Ana bloqueia a 12, e o cliente toca em "Sair" antes de a tela dele mudar
        await now.BlockField.FillAsync("12");
        await now.AskAsync(now.Button("Bloquear"), "Bloquear a comanda 12 até o fim da noite?");
        await now.ConfirmAsync("Bloquear");
        await Expect(now.Blocked).ToContainTextAsync("12");
        await Expect(queue.Shown(Blocked)).ToHaveCountAsync(0);
        await queue.LeaveAsync();

        // Então ele lê o motivo uma vez, na hora e depois que o trecho ao vivo se atualiza
        await Expect(queue.Shown(Blocked)).ToHaveCountAsync(1);
        await queue.WaitForSwapAsync();
        await Expect(queue.Shown(Blocked)).ToHaveCountAsync(1);
    }
}
