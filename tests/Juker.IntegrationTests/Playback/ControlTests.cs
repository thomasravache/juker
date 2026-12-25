using AwesomeAssertions;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Pausar e pular.</summary>
[Trait("Category", "Integration")]
public sealed class ControlTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pausar_vale_ate_continuar_ou_ate_a_virada_da_noite()
    {
        // Dado A tocando às 22:00
        await using var host = new PlaybackHost(db);
        host.MoveTo("22:00:00");
        using var tv = await host.OpenTvAsync(host.Rock);
        var a = (await host.RequestAsync(host.Rock, 12, "A"))[0].RequestId;
        await tv.IdleAsync();

        // Quando o bar pausa às 22:00 e às 22:05, então a TV fica sabendo, e a hora é a primeira
        await host.SetPausedAsync(host.Rock, paused: true);
        host.MoveTo("22:05:00");
        await host.SetPausedAsync(host.Rock, paused: true);
        (await tv.PlayAsync(a, 2)).Paused.Should().BeTrue();
        (await host.StatusAsync(host.Rock)).PausedAt.Should().Be(PlaybackHost.At("22:00:00"));
        (await host.StatusAsync(host.Samba)).Paused.Should().BeFalse();

        // Quando continua, então não há mais pausa
        await host.SetPausedAsync(host.Rock, paused: false);
        (await tv.PlayAsync(a, 2)).Paused.Should().BeFalse();
        (await host.StatusAsync(host.Rock)).PausedAt.Should().BeNull();

        // Dado a pausa das 05:59, quando a TV bate às 06:00, então ela não vale mais
        host.MoveTo("05:59:00", day: 2);
        await host.SetPausedAsync(host.Rock, paused: true);
        host.MoveTo("05:59:59", day: 2);
        (await tv.PlayAsync(a, 3)).Paused.Should().BeTrue();
        host.MoveTo("06:00:00", day: 2);
        (await tv.PlayAsync(a, 4)).Paused.Should().BeFalse();
        (await host.StatusAsync(host.Rock)).Paused.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pausar_vale_sem_TV_e_nao_segura_a_fila()
    {
        // Dado um bar que nunca teve TV, quando pausam, então a pausa vale
        await using var host = new PlaybackHost(db);
        await host.SetPausedAsync(host.Rock, paused: true);
        (await host.StatusAsync(host.Rock)).Should().Be(new PlayerStatus
        {
            Connected = false,
            Online = false,
            Paused = true,
            PausedAt = host.Now,
            Position = TimeSpan.Zero,
        });

        // E quando a TV chega, então a próxima começa e ela a deixa em pausa
        await host.RequestAsync(host.Rock, 12, "A");
        using var tv = await host.OpenTvAsync(host.Rock);
        var reply = await tv.IdleAsync();
        reply.Now!.Title.Should().Be("A");
        reply.Paused.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pular_a_atual_comeca_a_proxima_so_com_a_TV_no_ar()
    {
        // Dado A tocando, em pausa, e B e C esperando
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        await tv.PlayAsync(ids[0], 62.4);
        await host.SetPausedAsync(host.Rock, paused: true);

        // Quando o gerente pula outro pedido, então nada muda, nem a pausa
        var before = await host.StatusAsync(host.Rock);
        await host.SkipAsync(host.Rock, ids[1]);
        await host.SkipAsync(host.Rock, Guid.NewGuid());
        (await host.StatusAsync(host.Rock)).Should().Be(before);
        host.Queue.Finished.Should().BeEmpty();

        // Quando pula A com a TV calada há 15 s, então B já toca antes da batida seguinte, do zero e sem pausa
        host.Advance(15);
        await host.SkipAsync(host.Rock, ids[0]);
        host.Queue.Finished.Should().Equal((ids[0], FinishReason.Skipped));
        (await host.NowAsync(host.Rock))!.RequestId.Should().Be(ids[1]);
        var status = await host.StatusAsync(host.Rock);
        (status.Paused, status.Position).Should().Be((false, TimeSpan.Zero));
        var reply = await tv.PlayAsync(ids[0], 77.4);
        (reply.Now!.RequestId, reply.Now.StartAt, reply.Paused).Should().Be((ids[1], 0, false));

        // Quando pula B com a TV calada há 16 s, então B acaba e C espera a batida
        host.Advance(16);
        await host.SkipAsync(host.Rock, ids[1]);
        host.Queue.Finished[^1].Should().Be((ids[1], FinishReason.Skipped));
        (await host.NowAsync(host.Rock)).Should().BeNull();
        (await tv.IdleAsync()).Now!.RequestId.Should().Be(ids[2]);
    }

    [Theory]
    [InlineData("soundBlocked")]
    [InlineData("playerNotReady")]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pular_com_a_TV_sem_conseguir_tocar_so_encerra(string problem)
    {
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        await tv.SyncAsync(new TvMessage(ids[0], "loading", Problem: problem));

        await host.SkipAsync(host.Rock, ids[0]);
        host.Queue.Finished.Should().Equal((ids[0], FinishReason.Skipped));
        (await host.NowAsync(host.Rock)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pular_musica_parada_comeca_a_proxima()
    {
        // Dado A parada há 30 s num ponto com mais casas do que o Postgres guarda, como o que o navegador manda
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        await tv.PlayAsync(ids[0], 62.1234567);
        for (var elapsed = 0; elapsed < 30; elapsed += 10)
        {
            (await host.StatusAsync(host.Rock)).Problem.Should().BeNull();
            host.Advance(10);
            await tv.PlayAsync(ids[0], 62.1234567);
        }

        (await host.StatusAsync(host.Rock)).Problem.Should().Be(PlayerProblem.NotAdvancing);
        await host.SkipAsync(host.Rock, ids[0]);
        (await host.NowAsync(host.Rock))!.RequestId.Should().Be(ids[1]);
        (await host.StatusAsync(host.Rock)).Problem.Should().BeNull("B acabou de começar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pular_nao_zera_as_falhas_nem_solta_o_freio()
    {
        // Dado duas falhas seguidas e C tocando
        await using var host = new PlaybackHost(db);
        host.SetHousePlaylist(host.Rock, "Casa 1", "Casa 2");
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D", "E")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        await tv.FailAsync(ids[0]);
        await tv.FailAsync(ids[1]);

        // Quando o gerente pula C, então D começa; quando ela falha, é a terceira
        await host.SkipAsync(host.Rock, ids[2]);
        (await host.NowAsync(host.Rock))!.RequestId.Should().Be(ids[3]);
        var braked = await tv.FailAsync(ids[3]);
        (braked.Now, braked.RetryIn).Should().Be((null, 30));

        // Quando pulam o que já acabou, com o freio esperando, então nada começa
        await host.SkipAsync(host.Rock, ids[3]);
        (await host.NowAsync(host.Rock)).Should().BeNull();

        // Quando pulam a música da tentativa, então outra da casa começa na hora, porque o freio continua ligado
        host.Advance(30);
        var retry = (await tv.IdleAsync()).Now!;
        retry.Title.Should().Be("Casa 1");
        (await host.StatusAsync(host.Rock)).Problem.Should().Be(PlayerProblem.VideosFailing);
        await host.SkipAsync(host.Rock, retry.RequestId!.Value);
        (await host.NowAsync(host.Rock))!.Media.Title.Should().Be("Casa 2");
        (await host.StatusAsync(host.Rock)).Problem.Should().Be(PlayerProblem.VideosFailing);
    }

    [Theory]
    [InlineData("playing", 62, null)]
    [InlineData("ended", 62, null)]
    [InlineData("failed", 2, "broken")]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pular_e_bater_ao_mesmo_tempo_comeca_so_a_proxima(string state, double played, string? failure)
    {
        await using var host = new PlaybackHost(db);
        for (var round = 1; round <= 6; round++)
        {
            // Dado A tocando há 1 min num bar novo, com a TV no ar
            var venue = host.AddVenue();
            using var tv = await host.OpenTvAsync(venue);
            var ids = (await host.RequestAsync(venue, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
            await tv.IdleAsync();
            host.Advance(60);
            await tv.PlayAsync(ids[0], 60);
            var (started, finished) = (host.Queue.Started.Count, host.Queue.Finished.Count);

            // Quando dois toques em pular e três batidas sobre A chegam juntos
            var beat = new TvMessage(ids[0], state, 62, played, failure);
            Func<Task> skip = () => host.SkipAsync(venue, ids[0]);
            Func<Task> sync = () => tv.SyncAsync(beat);
            await PlaybackHost.TogetherAsync(skip, sync, sync, skip, sync);

            // Então A acabou uma vez, e só B começou
            host.Queue.Finished.Skip(finished).Should().ContainSingle("rodada {0}", round).Which.RequestId.Should().Be(ids[0]);
            host.Queue.Started.Skip(started).Should().Equal([ids[1]], "rodada {0}", round);
            (await tv.IdleAsync()).Now!.RequestId.Should().Be(ids[1]);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pausar_e_bater_ao_mesmo_tempo_guarda_os_dois()
    {
        await using var host = new PlaybackHost(db);
        for (var round = 1; round <= 6; round++)
        {
            var venue = host.AddVenue();
            using var tv = await host.OpenTvAsync(venue);
            var a = (await host.RequestAsync(venue, 12, "A"))[0].RequestId;
            await tv.IdleAsync();

            // Quando a pausa e a posição são gravadas juntas, então nenhuma apaga a outra
            await PlaybackHost.TogetherAsync(
                () => host.SetPausedAsync(venue, paused: true),
                () => tv.PlayAsync(a, 62.4),
                () => host.SetPausedAsync(venue, paused: true),
                () => tv.PlayAsync(a, 62.4));
            var status = await host.StatusAsync(venue);
            (status.Paused, status.Position).Should().Be((true, TimeSpan.FromSeconds(62.4)), "rodada {0}", round);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Varias_operacoes_no_mesmo_escopo_veem_o_que_mudou_fora_dele()
    {
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();

        await host.CallAsync(async (playback, ct) =>
        {
            // Dado um escopo que já leu e já gravou o estado do bar
            await playback.SetPausedAsync(host.Rock.Id, paused: true, ct);
            (await playback.GetStatusAsync(host.Rock.Id, ct)).Position.Should().Be(TimeSpan.Zero);

            // Quando a TV grava outra posição e outro problema, então ele os vê, e a gravação dele não os desfaz
            await tv.SyncAsync(new TvMessage(ids[0], "playing", 62.4, 4, Problem: "soundBlocked"));
            await playback.SetPausedAsync(host.Rock.Id, paused: false, ct);
            var status = await playback.GetStatusAsync(host.Rock.Id, ct);
            (status.Paused, status.Position, status.Problem).Should().Be((false, TimeSpan.FromSeconds(62.4), PlayerProblem.SoundBlocked));

            // E pular segue o que a TV contou por último: com o som bloqueado, não começa outra
            await playback.SkipAsync(host.Rock.Id, ids[0], ct);
            (await host.NowAsync(host.Rock)).Should().BeNull();

            // Com o som de volta, começa
            (await tv.IdleAsync()).Now!.RequestId.Should().Be(ids[1]);
            await playback.SkipAsync(host.Rock.Id, ids[1], ct);
            return true;
        });

        (await host.NowAsync(host.Rock))!.RequestId.Should().Be(ids[2]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Relogio_com_fracao_de_microssegundo_nao_muda_as_bordas()
    {
        // Dado um relógio com mais precisão do que o Postgres guarda, e A tocando
        await using var host = new PlaybackHost(db);
        host.MoveTo("05:55:00", day: 2);
        host.Factory.Time.Advance(TimeSpan.FromTicks(7));
        using var tv = await host.OpenTvAsync(host.Rock);
        await host.RequestAsync(host.Rock, 12, "A");
        await tv.IdleAsync();

        // Quando passam 15 s exatos da última batida, então a TV ainda está no ar
        host.Advance(15);
        (await host.StatusAsync(host.Rock)).Online.Should().BeTrue();

        // Quando a noite vira e são 10 min exatos de silêncio, então A continua
        host.Advance(585);
        (await tv.IdleAsync()).Now!.Title.Should().Be("A");
        host.Queue.Finished.Should().BeEmpty();
    }
}
