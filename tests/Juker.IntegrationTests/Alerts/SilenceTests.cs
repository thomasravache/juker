using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>TV com sinal, mas sem música saindo.</summary>
[Trait("Category", "Integration")]
public sealed class SilenceTests(PostgresFixture db)
{
    private const string Silence = "Bar do Rock em silêncio há 2 min.";

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-04")]
    public async Task Som_bloqueado_que_vira_videos_falhando_gera_um_aviso_de_cada_e_uma_volta()
    {
        // Dado o Bar do Rock com a TV tocando
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        using var tv = await host.ConnectTvAsync(await host.AddBarAsync("rock", "Bar do Rock"));
        await tv.PlayAsync();

        // Quando o som fica bloqueado às 09:01:00, então 1 min 59 s depois ainda não há aviso, e aos 2 min há
        await ReportAtAsync("09:01:00");
        await ReportAtAsync("09:02:59");
        inbox.Calls.Should().BeEmpty();
        await ReportAtAsync("09:03:00");
        inbox.Texts.Should().Equal(Silence);

        // Quando três músicas falham em seguida, então sai o dos vídeos
        await tv.FailAsync();
        await tv.FailAsync();
        await tv.FailAsync();
        await host.CheckAsync();
        inbox.Texts.Should().Equal(Silence, "Os vídeos estão falhando no Bar do Rock.");

        // Quando às 09:03:30 uma da casa toca 6 s, então sai a volta, contada desde o começo do silêncio
        host.MoveTo("09:03:30");
        await tv.PlayForAsync(6);
        await host.CheckAsync();
        inbox.Texts.Should().Equal(
            Silence, "Os vídeos estão falhando no Bar do Rock.", "Voltou ao normal no Bar do Rock (2 min).");

        async Task ReportAtAsync(string hour)
        {
            host.MoveTo(hour);
            await tv.ReportAsync("soundBlocked");
            await host.CheckAsync();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0008:IT-04")]
    public async Task Player_que_nao_abre_e_musica_parada_tambem_sao_silencio(bool notReady)
    {
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        using var tv = await host.ConnectTvAsync(await host.AddBarAsync("rock", "Bar do Rock"));
        await BeatUntilAsync(from: 0, to: 60);

        // Quando a primeira leitura do silêncio é às 09:01:00, então 1 min 59 s depois ainda não há aviso, e aos 2 min há
        await host.CheckAsync();
        await BeatUntilAsync(from: 70, to: 170);
        await BeatUntilAsync(from: 179, to: 179);
        await host.CheckAsync();
        inbox.Calls.Should().BeEmpty();
        await BeatUntilAsync(from: 180, to: 180);
        await host.CheckAsync();
        inbox.Texts.Should().Equal(Silence);

        // De 10 em 10 s: com mais de 15 s sem falar, a TV estaria voltando, e a conta da música parada recomeçaria
        async Task BeatUntilAsync(int from, int to)
        {
            for (var second = from; second <= to; second += 10)
            {
                host.MoveTo($"09:{second / 60:D2}:{second % 60:D2}");
                await tv.StayStillAsync();
                if (notReady)
                {
                    await tv.ReportAsync("playerNotReady");
                }
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-04")]
    public async Task Bar_sem_pedido_e_sem_playlist_da_casa_tambem_esta_em_silencio()
    {
        // Dado um bar sem playlist da casa, em que toca o único pedido da noite
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        var rock = await host.AddSilentBarAsync("rock", "Bar do Rock");
        await host.ImportAsync(rock, house: false, "Evidências");
        await RequestAsync(host, rock, "Evidências");
        using var tv = await host.ConnectTvAsync(rock);
        await tv.PlayAsync();
        await host.CheckAsync();

        // Quando ele acaba às 09:01:00 e ninguém pede outro
        host.MoveTo("09:01:00");
        await tv.EndAsync();
        await host.CheckAsync();
        host.MoveTo("09:02:59");
        await tv.IdleAsync();
        await host.CheckAsync();
        inbox.Calls.Should().BeEmpty();

        // Então aos 2 min sai o aviso
        host.MoveTo("09:03:00");
        await tv.IdleAsync();
        await host.CheckAsync();
        inbox.Texts.Should().Equal(Silence);
    }

    private static async Task RequestAsync(AlertsHost host, VenueInfo venue, string title)
    {
        var song = await host.Factory.SearchByTitleAsync(venue, title);
        var guest = new GuestIdentity(venue.Id, new DateOnly(2030, 1, 1), 12, Guid.NewGuid());
        var result = await host.CallAsync((IQueueModule queue, CancellationToken ct) => queue.AddAsync(guest, song.MediaId, ct));
        result.Error.Should().BeNull();
    }
}
