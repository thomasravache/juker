using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>O relógio do navegador nas telas do cliente, onde o envio do primeiro segundo da página não vale (SPEC-0024).</summary>
internal static class GuestClock
{
    private const int UntilFormsWork = 1_000;

    /// <summary>
    /// Põe na página o relógio que o teste adianta. O do Playwright conta o <c>performance.now()</c> desde a primeira página;
    /// aqui ele recomeça em cada uma, como no navegador.
    /// </summary>
    public static async Task InstallClockAsync(this IPage page)
    {
        await page.Clock.InstallAsync();
        await page.AddInitScriptAsync(
            """
            document.addEventListener('readystatechange', () => {
              const now = performance.now.bind(performance);
              const opened = now();
              performance.now = () => now() - opened;
            }, { once: true });
            """);
    }

    /// <summary>Adianta a página até os formulários dela valerem.</summary>
    public static Task WaitForFormsAsync(this IPage page) => page.Clock.RunForAsync(UntilFormsWork);

    /// <summary>Para o relógio e abre a página de novo: daqui em diante ele só anda quando o teste manda.</summary>
    public static async Task StopClockAsync(this IPage page)
    {
        var now = await page.EvaluateAsync<long>("() => Date.now()");
        await page.Clock.PauseAtAsync(DateTimeOffset.FromUnixTimeMilliseconds(now).AddMinutes(1).UtcDateTime);
        await page.ReloadAsync();
    }

    /// <summary>Com o relógio de verdade, espera a página aparecer na tela e ficar à vista por este tempo, em milissegundos.</summary>
    public static Task WaitOnScreenAsync(this IPage page, int milliseconds) => page.WaitForFunctionAsync(
        "time => performance.now() - performance.getEntriesByName('first-contentful-paint')[0]?.startTime >= time", milliseconds);

    /// <summary>
    /// Toca neste ponto da janela, esteja o que estiver ali. Se o toque enviou um formulário, espera a página nova.
    /// </summary>
    public static async Task TapAsync(this IPage page, (float X, float Y) point)
    {
        await page.EvaluateAsync(
            """
            () => {
              window.__enviou = false;
              window.addEventListener('submit', event => { window.__enviou = !event.defaultPrevented; });
            }
            """);
        await page.Mouse.ClickAsync(point.X, point.Y);
        await page.WaitForFunctionAsync("() => !window.__enviou && document.readyState === 'complete'");
    }

    /// <summary>O meio do botão, na janela, depois de rolar a página até ele ficar longe da navegação fixa.</summary>
    public static async Task<(float X, float Y)> CenterAsync(this ILocator button)
    {
        await button.EvaluateAsync("button => button.scrollIntoView({ block: 'center', behavior: 'instant' })");
        var box = (await button.BoundingBoxAsync())!;
        return (box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }
}
