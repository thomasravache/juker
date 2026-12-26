using System.Globalization;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>
/// O peso e a rapidez do pacote no celular, com o cache vazio. Só roda contra ele: quem chama são os testes de mesma tag do
/// <c>Juker.IntegrationTests</c>, que leem os números na saída (SPEC-0036, seção 6).
/// </summary>
[Trait("Category", "E2E")]
public sealed class PackageMeasureTests(PlaywrightFixture browsers) : IClassFixture<PlaywrightFixture>
{
    private const int Requests = 3;
    private const int Openings = 3;
    private const int BytesPerSecond = 200_000;
    private const int LatencyMilliseconds = 150;
    private const int CpuSlowdown = 4;

    private const string WatchFocus =
        """
        addEventListener('focusin', event => {
          if (event.target.name === 'comanda') {
            window.__foco ??= performance.now();
          }
        }, true);
        """;

    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    [Fact]
    [Trait("Spec", "SPEC-0036:IT-04")]
    public async Task Entrada_e_JavaScript_do_cliente_cabem_no_limite()
    {
        // Dado um celular que nunca abriu o Juker e o código lido no painel
        var bar = BarOfPackage();
        using var journey = new Journey();
        var panel = await BarPanel.SignInAsync(await browsers.NewAdminPageAsync(mobile: false), bar);
        var code = await panel.ReadCodeAsync();
        var phone = new Phone(await browsers.NewGuestPageAsync(BrowserKind.Chromium), "12");
        var meter = await NetworkMeter.StartAsync(phone.Page);

        // Quando ele abre a entrada
        await phone.Entry.OpenAsync(bar.Address);
        await phone.Page.EvaluateAsync("() => document.fonts.ready.then(() => true)");
        await meter.UntilQuietAsync();
        var entry = meter.Files;
        entry.Select(file => Path.GetExtension(new Uri(file.Url).AbsolutePath)).Should().Contain([".css", ".js", ".woff2"]);
        entry.Should().OnlyContain(file => file.Bytes > 0, "o cache está vazio");

        // E entra e pede três músicas, cada uma em Buscar e depois na Fila
        await phone.EnterAgainAsync(code);
        for (var position = 1; position <= Requests; position++)
        {
            await phone.Inside.OpenSearchAsync();
            await phone.Search.SearchAsync("ensaio geral");
            await phone.Inside.RequestFirstAsync();
            await Expect(phone.Queue.Shown($"Pedido feito! É a {position}ª da fila.")).ToBeVisibleAsync();
        }

        await meter.UntilQuietAsync();
        var fragment = await ReadFragmentAsync(phone, meter);

        // Então a saída traz os números, e os dois totais cabem no limite
        var (entryWeight, scriptWeight) = (PageWeight.OfEntry(entry), PageWeight.OfScripts(meter.Files));
        Tell($"Peso da entrada: {entryWeight.Total} bytes (limite {PageWeight.EntryLimit})");
        Tell($"JavaScript do cliente: {scriptWeight.Total} bytes (limite {PageWeight.ScriptLimit})");
        Tell($"Trecho da Fila com {Requests} pedidos: {fragment} bytes");
        scriptWeight.Total.Should().BePositive();
        entryWeight.Problem.Should().BeNull();
        scriptWeight.Problem.Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0036:IT-05")]
    public async Task Tempo_ate_a_entrada_responder_ao_toque_na_rede_lenta()
    {
        var bar = BarOfPackage();
        using var journey = new Journey();
        var times = new List<double>();
        for (var opening = 1; opening <= Openings; opening++)
        {
            journey.Step($"abertura {opening}");
            times.Add(await OpenSlowlyAsync(bar));
        }

        // Só informa: na máquina dividida do CI o tempo passa da meta sem defeito nenhum
        times.Sort();
        Tell($"Tempo até responder: {string.Join(" / ", times.Select(Seconds))}; mediana {Seconds(times[Openings / 2])}; meta 3 s");
    }

    private static RehearsalBar BarOfPackage()
    {
        var reason = JourneyTarget.MeasureSkipReason(Environment.GetEnvironmentVariable);
        Assert.SkipWhen(reason is not null, reason ?? "");
        return RehearsalBar.Of(JourneyTarget.Read(Environment.GetEnvironmentVariable)!);
    }

    /// <summary>Do início da navegação até o toque no campo pôr o foco nele, em segundos, num navegador sem cache.</summary>
    private async Task<double> OpenSlowlyAsync(RehearsalBar bar)
    {
        var page = await browsers.NewGuestPageAsync(BrowserKind.Chromium);
        await page.AddInitScriptAsync(WatchFocus);
        var cdp = await page.Context.NewCDPSessionAsync(page);
        await cdp.SendAsync("Network.enable");
        await cdp.SendAsync("Network.emulateNetworkConditions", new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["offline"] = false,
            ["latency"] = LatencyMilliseconds,
            ["downloadThroughput"] = BytesPerSecond,
            ["uploadThroughput"] = BytesPerSecond,
        });
        await cdp.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object>(StringComparer.Ordinal) { ["rate"] = CpuSlowdown });

        // Os módulos da página já rodaram quando ela diz DOMContentLoaded
        await page.GotoAsync(bar.Address.ToString(), new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        await new EntryScreen(page).Comanda.ClickAsync();
        var focused = await page.WaitForFunctionAsync("() => window.__foco");
        return await focused.JsonValueAsync<double>() / 1_000;
    }

    /// <summary>Quantos bytes vêm quando a Fila se atualiza.</summary>
    private static async Task<long> ReadFragmentAsync(Phone phone, NetworkMeter meter)
    {
        var before = meter.Files.Count;
        await phone.Queue.WaitForNewsAsync();
        ReceivedFile? fragment = null;
        await Waiting.UntilAsync("a Fila se atualiza", () =>
        {
            fragment = meter.Files.Skip(before).FirstOrDefault(
                file => new Uri(file.Url).AbsolutePath.EndsWith("/fila/trecho", StringComparison.Ordinal));
            return Task.FromResult(fragment is not null);
        });
        return fragment!.Bytes;
    }

    private static string Seconds(double seconds) => string.Create(Portuguese, $"{seconds:0.00} s");

    private static void Tell(string line) => TestContext.Current.TestOutputHelper!.WriteLine(line);
}
