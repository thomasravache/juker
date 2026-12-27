using System.Net;
using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

[Trait("Category", "Integration")]
public sealed class SlowInboxTests(PostgresFixture db)
{
    private const string NoSignal = "TV do Bar do Rock sem sinal há 5 min.";

    // Só contra impasse: com o relógio falso adiantado, a leitura acaba na hora.
    private static readonly TimeSpan Deadlock = TimeSpan.FromSeconds(30);

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-08")]
    public async Task Destino_que_nao_responde_nao_segura_o_Juker_e_o_aviso_seguinte_chega()
    {
        // Dado um destino que segura a resposta e a TV do Rock calada há 5 min
        var ct = TestContext.Current.CancellationToken;
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        var rock = await host.AddBarAsync("rock", "Bar do Rock");
        var samba = await host.AddBarAsync("samba", "Bar do Samba");
        using var rockTv = await host.ConnectTvAsync(rock);
        using var sambaTv = await host.ConnectTvAsync(samba);
        await rockTv.PlayAsync();
        host.MoveTo("09:05:00");
        await sambaTv.PlayAsync();
        inbox.IsHolding = true;

        // Quando a leitura começa e o destino recebe a chamada
        var check = host.CheckAsync();
        await inbox.ReceivedAsync(1);
        var second = host.CheckAsync();

        // Então a página e a TV do outro bar respondem com o envio ainda esperando, e a segunda leitura espera a vez
        using var browser = host.Client();
        using (var page = await browser.GetAsync(new Uri("/b/rock", UriKind.Relative), ct))
        {
            page.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await sambaTv.PlayAsync();
        check.IsCompleted.Should().BeFalse("o destino ainda não respondeu");
        second.IsCompleted.Should().BeFalse("uma leitura de cada vez");

        // E depois de duas vezes 5 s ele desiste: duas chamadas iguais e uma linha no log, sem o endereço
        await PassFiveSecondsAsync();
        await inbox.ReceivedAsync(2);
        check.IsCompleted.Should().BeFalse("a segunda tentativa também espera");
        await PassFiveSecondsAsync();
        await check.WaitAsync(Deadlock, ct);
        await second.WaitAsync(Deadlock, ct);
        inbox.Texts.Should().Equal(NoSignal, NoSignal);
        host.Log.ShouldSay("Aviso não entregue: o destino não respondeu.");
        inbox.ShouldNotAppearIn(string.Join('\n', host.Log.Lines));

        // Quando o destino volta, o aviso perdido não se repete, e o da volta chega
        inbox.IsHolding = false;
        await host.CheckAsync();
        inbox.Calls.Should().HaveCount(2);
        await rockTv.PlayAsync();
        await host.CheckAsync();
        inbox.Texts.Should().Equal(NoSignal, NoSignal, "Voltou ao normal no Bar do Rock (5 min).");

        // O prazo tem de estar correndo antes de o relógio andar
        async Task PassFiveSecondsAsync()
        {
            await host.Clock.AsleepUntilAsync(host.Clock.GetUtcNow().AddSeconds(5), ct);
            host.Clock.Advance(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-08")]
    public async Task Destino_que_recusa_deixa_no_log_so_o_status()
    {
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        using var tv = await host.ConnectTvAsync(await host.AddBarAsync("rock", "Bar do Rock"));
        await tv.PlayAsync();
        inbox.AnswerNext(500, 500);

        await host.CheckAtAsync("09:05:00");

        inbox.Texts.Should().Equal(NoSignal, NoSignal);
        host.Log.ShouldSay("Aviso não entregue: o destino respondeu 500.");
        inbox.ShouldNotAppearIn(string.Join('\n', host.Log.Lines));

        // E todo aviso, entregue ou não, também está no log
        host.Log.Entries.Should().Contain(line => string.Equals(line.Level, "Warning", StringComparison.Ordinal) && line.Message.Contains(NoSignal, StringComparison.Ordinal));
    }
}
