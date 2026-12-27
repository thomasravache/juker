using System.Collections.Concurrent;
using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure.Telemetry;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>O laço de 30 s: quando ele roda e quando não.</summary>
[Trait("Category", "Integration")]
public sealed class LoopTests(PostgresFixture db)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-09")]
    public async Task Aviso_sai_sem_ninguem_chamar_a_leitura_e_a_primeira_e_30_s_depois_da_subida()
    {
        // Dado o laço ligado e a TV do Rock tocando
        var ct = TestContext.Current.CancellationToken;
        var readings = new ConcurrentQueue<DateTimeOffset>();
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri, loop: true, configure: factory =>
            factory.ConfigureServices(services => services.Wrap<IConnectedVenues>(
                (inner, provider) => new ObservedVenues(inner, provider.GetRequiredService<TimeProvider>(), readings))));
        var start = host.Clock.GetUtcNow();
        using var tv = await host.ConnectTvAsync(await host.AddBarAsync("rock", "Bar do Rock"));
        await tv.PlayAsync();

        // Quando passam os primeiros 30 s, então vem a primeira leitura
        await host.Clock.AsleepUntilAsync(start + Interval, ct);
        host.Clock.Advance(Interval);
        await Eventually.UntilAsync("a primeira leitura", () => Task.FromResult(!readings.IsEmpty), Timeout, ct);
        readings.First().Should().Be(start + Interval);

        // E, com a TV calada e o relógio andando de 30 em 30 s, o aviso chega
        await Eventually.UntilAsync(
            "o aviso no destino",
            () => Task.FromResult(inbox.Calls.Count > 0),
            Timeout,
            ct,
            onTick: () => host.Clock.Advance(Interval),
            tickEvery: TimeSpan.FromMilliseconds(100));

        // Os minutos são os da hora em que o laço leu, e com o relógio solto não são sempre os mesmos
        inbox.Texts[0].Should().MatchRegex(@"^TV do Bar do Rock sem sinal há \d+ min\.$");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-09")]
    public async Task MonitorEnabled_vazia_vale_como_ausente_e_o_laco_roda()
    {
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(
            db, inbox.Address.AbsoluteUri, loop: true, configure: factory => factory.UseSetting("Alerts:MonitorEnabled", ""));
        var start = host.Clock.GetUtcNow();

        // O host sobe e responde
        using var browser = host.Client();
        using var response = await browser.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // E o laço espera a hora da primeira leitura
        await host.Clock.AsleepUntilAsync(start + Interval, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://avisos.exemplo/x")]
    [InlineData("http://127.0.0.1.avisos.exemplo/x")]
    [InlineData("ftp://avisos.exemplo/x")]
    [InlineData("avisos.exemplo")]
    [Trait("Spec", "SPEC-0008:IT-09")]
    public async Task Sem_endereco_ou_com_endereco_invalido_o_Juker_sobe_sem_avisos(string address)
    {
        await using var host = new AlertsHost(db, address, loop: true);
        var start = host.Clock.GetUtcNow();
        using var tv = await host.ConnectTvAsync(await host.AddBarAsync("rock", "Bar do Rock"));
        await tv.PlayAsync();

        // O host sobe e responde
        using var browser = host.Client();
        using var response = await browser.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // O laço não roda, e uma leitura com a TV calada não tenta mandar nada
        host.Clock.WakeUps.Should().NotContain(start + Interval);
        await host.CheckAtAsync("09:05:00");
        var log = string.Join('\n', host.Log.Lines);
        log.Should().NotContain("Aviso não entregue");

        // E só o endereço errado gera a linha de erro, sem o valor
        if (address.Length > 0)
        {
            host.Log.ShouldSay("A configuração Alerts:WebhookUrl precisa ser um endereço https://.");
            log.Should().NotContain("avisos.exemplo");
        }
        else
        {
            log.Should().NotContain("precisa ser um endereço https://");
        }
    }
}
