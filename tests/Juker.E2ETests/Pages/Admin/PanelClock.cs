using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Admin;

/// <summary>O relógio do navegador no painel, onde o envio do primeiro segundo da página não vale (SPEC-0023).</summary>
internal static class PanelClock
{
    private const int UntilFormsWork = 1_000;

    /// <summary>
    /// Põe na página o relógio que o teste adianta. O <c>performance.now()</c> dele não recomeça em cada página, e não faz falta: sem
    /// saber quando a página apareceu, a trava conta de quando o arquivo dela rodou.
    /// </summary>
    public static Task InstallClockAsync(this IPage page) => page.Clock.InstallAsync();

    /// <summary>Adianta a página até os formulários dela valerem.</summary>
    public static Task WaitForFormsAsync(this IPage page) => page.Clock.RunForAsync(UntilFormsWork);

    /// <summary>
    /// Com o relógio de verdade, espera a página aparecer na tela e ficar à vista por este tempo, em milissegundos.
    /// </summary>
    public static Task WaitOnScreenAsync(this IPage page, int milliseconds) => page.WaitForFunctionAsync(
        "time => performance.now() - performance.getEntriesByName('first-contentful-paint')[0]?.startTime >= time", milliseconds);

    /// <summary>
    /// Para o relógio e abre a página de novo: daqui em diante ele só anda quando o teste manda, e o trecho não muda sozinho.
    /// </summary>
    public static async Task StopClockAsync(this IPage page)
    {
        var now = await page.EvaluateAsync<long>("() => Date.now()");
        await page.Clock.PauseAtAsync(DateTimeOffset.FromUnixTimeMilliseconds(now).AddMinutes(1).UtcDateTime);
        await page.ReloadAsync();
    }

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

    /// <summary>Faz o que troca a página e espera a nova carregar.</summary>
    public static async Task ReplaceAsync(this IPage page, Func<Task> action)
    {
        await page.EvaluateAsync("() => { window.__antiga = true; }");
        await action();
        await page.WaitForFunctionAsync("() => window.__antiga !== true && document.readyState === 'complete'");
    }

    /// <summary>O meio do botão, na janela.</summary>
    public static async Task<(float X, float Y)> CenterAsync(this ILocator button)
    {
        var box = (await button.BoundingBoxAsync())!;
        return (box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }
}
