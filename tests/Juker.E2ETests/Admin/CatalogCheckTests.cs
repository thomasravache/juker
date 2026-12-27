using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Admin;

/// <summary>O catálogo fica 8 dias sem conferência, a Ana vê o aviso, e a conferência que volta tira o vídeo que sumiu (SPEC-0038).</summary>
[Trait("Category", "E2E")]
public sealed partial class CatalogCheckTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Stays = "Continua no Ar";
    private const string Vanishes = "Vai Sumir";

    [Fact]
    [Trait("Spec", "SPEC-0038:E2E-01")]
    public async Task O_aviso_aparece_no_celular_e_some_quando_a_conferencia_volta_a_funcionar()
    {
        // Dado um bar com uma música que o YouTube falso conhece e outra que ele não conhece, e a cota do dia acabada
        var bar = await AdminBar.CreateAsync(app);
        await bar.AddSongsAsync((Stays, "E2Efica0001"), (Vanishes, "E2Esumiu001"));
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var now = new NowScreen(page);
        app.IsVideoQuotaOver = true;
        try
        {
            // Quando passam 8 dias e a Ana entra, então vê há quantos dias o catálogo não é conferido
            await app.Control.AdvanceClockAsync(TimeSpan.FromDays(8));
            await EnterAsync(page, bar);
            await Expect(now.CatalogWarning).ToBeVisibleAsync();
            var warning = Warning().Match((await now.CatalogWarning.InnerTextAsync()).Trim());
            warning.Success.Should().BeTrue("o aviso é a frase inteira");
            int.Parse(warning.Groups["days"].Value, CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(8);
            (await now.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "o aviso cabe na tela");
            (await now.TooSmallAsync()).Should().BeEmpty();
            await playwright.AssertNoA11yViolationsAsync(page);
        }
        finally
        {
            app.IsVideoQuotaOver = false;
        }

        // Quando o YouTube falso volta ao normal e o catálogo é conferido, então o aviso some da página recarregada
        var check = await app.Control.RunAdminAsync(["check-catalog"]);
        check.ExitCode.Should().Be(0, "a conferência tem de dar certo. Erros:\n{0}", check.Error);
        await page.ReloadAsync();
        await Expect(now.Shown(bar.Name)).ToBeVisibleAsync();
        await Expect(now.CatalogWarning).ToHaveCountAsync(0);

        // E a comanda 12, com o código que o painel mostra, acha a que ficou e não acha a que sumiu
        await SearchAsGuestAsync(bar, await now.ReadTvCodeAsync());
    }

    private async Task EnterAsync(IPage page, AdminBar bar)
    {
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        await Expect(new NowScreen(page).Shown(bar.Name)).ToBeVisibleAsync();
    }

    private async Task SearchAsGuestAsync(AdminBar bar, string code)
    {
        var phone = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var entry = new EntryScreen(phone);
        var search = new SearchScreen(phone);
        await entry.OpenAsync(new Uri(app.HostUrl, bar.Path));
        await entry.FillAsync("12", code);
        await entry.EnterAsync();

        await search.SearchAsync("continua no ar");
        await Expect(search.Songs.Filter(new() { HasText = Stays })).ToHaveCountAsync(1);

        await search.SearchAsync("vai sumir");
        await Expect(search.Field).ToHaveValueAsync("vai sumir");
        await Expect(search.Songs.Filter(new() { HasText = Vanishes })).ToHaveCountAsync(0);
    }

    [GeneratedRegex(
        @"^Faz (?<days>\d+) dias que o catálogo não é conferido no YouTube\. Avise quem instalou o Juker\.$",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Warning();
}
