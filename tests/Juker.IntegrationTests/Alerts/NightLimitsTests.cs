using System.Globalization;
using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

[Trait("Category", "Integration")]
public sealed class NightLimitsTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0008:IT-05")]
    public async Task Antes_da_primeira_musica_com_a_casa_fechada_e_depois_da_virada_nada_sai()
    {
        // Dado, às 05:40, um bar com a TV sem som desde o começo e três que tocam
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri, "05:40:00", day: 2);
        using var opening = await host.ConnectTvAsync(await host.AddSilentBarAsync("abrindo", "Bar Abrindo"));
        var closed = await host.AddBarAsync("fechado", "Bar Fechado");
        using var closedTv = await host.ConnectTvAsync(closed);
        var paused = await host.AddBarAsync("pausado", "Bar Pausado");
        using var pausedTv = await host.ConnectTvAsync(paused);
        using var rock = await host.ConnectTvAsync(await host.AddBarAsync("rock", "Bar do Rock"));
        var sent = new List<string>();

        // Quando CheckAsync roda de minuto em minuto até as 06:15
        for (var at = new TimeOnly(5, 40); at <= new TimeOnly(6, 15); at = at.AddMinutes(1))
        {
            host.MoveTo(at.ToString("HH:mm:ss", CultureInfo.InvariantCulture), day: 2);

            // A primeira passa 4 min sem som e se cala, sem nunca ter tocado
            if (at <= new TimeOnly(5, 44))
            {
                await opening.ReportAsync("soundBlocked");
            }

            // A segunda e a terceira tocam até as 05:45, quando alguém fecha a casa e desliga a TV
            if (at <= new TimeOnly(5, 45))
            {
                await closedTv.PlayAsync();
                await pausedTv.PlayAsync();
            }

            if (at == new TimeOnly(5, 45))
            {
                await host.PauseRequestsAsync(closed);
                await host.PauseMusicAsync(paused);
            }

            // A quarta se cala às 05:50 e volta a tocar às 06:10
            if (at <= new TimeOnly(5, 50) || at >= new TimeOnly(6, 10))
            {
                await rock.PlayAsync();
            }

            var before = inbox.Calls.Count;
            await host.CheckAsync();
            sent.AddRange(inbox.Texts.Skip(before).Select(text => $"{at:HH:mm} {text}"));
        }

        // Então só a quarta gera aviso, e a virada o encerra sem mensagem
        sent.Should().Equal("05:55 TV do Bar do Rock sem sinal há 5 min.");
    }
}
