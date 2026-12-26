using System.Text.RegularExpressions;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Tv;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>O painel do gerente, na tela "Agora".</summary>
internal sealed partial class BarPanel
{
    private BarPanel(IPage page) => Now = new NowScreen(page);

    public NowScreen Now { get; }

    public static async Task<BarPanel> SignInAsync(IPage page, RehearsalBar bar)
    {
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(bar.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        var panel = new BarPanel(page);
        await Expect(panel.Now.NowPlaying).ToBeVisibleAsync();
        return panel;
    }

    /// <summary>Os 4 números de "Código da TV".</summary>
    public async Task<string> ReadCodeAsync() => Code().Match(await Now.Shown("Código da TV:").InnerTextAsync()).Value;

    /// <summary>"Tocando agora" tem esta música, com quem pediu, e "Fila" tem estas, nesta ordem, e mais nenhuma.</summary>
    public async Task ShouldShowAsync(string title, string who, params BarSong[] next)
    {
        await Now.WaitForNewsAsync();
        await Expect(Now.NowPlaying).ToContainTextAsync(title);
        await Expect(Now.NowPlaying).ToContainTextAsync(who);
        await Phone.ShouldListAsync(Now.Waiting.Locator(".song-title"), next);
        if (next.Length == 0)
        {
            await Expect(Now.Queue).ToContainTextAsync("A fila está vazia");
        }
    }

    [GeneratedRegex(@"\d{4}", RegexOptions.None, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Code();
}
