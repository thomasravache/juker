using AwesomeAssertions;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>A TV de mentira, com as regras de situação e controle da SPEC-0020.</summary>
[Trait("Category", "Integration")]
public sealed class FakePlaybackTests(PostgresFixture db)
{
    private static readonly TimeSpan Position = TimeSpan.FromSeconds(42);

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task TV_que_falou_ha_ate_quinze_segundos_esta_no_ar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma TV que nunca falou, então ela está fora do ar
        await using var host = new FakesHost(db);
        var silent = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        silent.Online.Should().BeFalse();
        silent.LastSeenAt.Should().BeNull();

        // Quando ela fala, então a situação traz o ponto da música, o problema e a hora, por 15 segundos
        var seenAt = host.Time.GetUtcNow();
        host.Playback.Report(host.Venue, Position, PlayerProblem.SoundBlocked);
        host.Time.Advance(TimeSpan.FromSeconds(15));
        var online = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        online.Online.Should().BeTrue();
        online.LastSeenAt.Should().Be(seenAt);
        online.Position.Should().Be(Position);
        online.Problem.Should().Be(PlayerProblem.SoundBlocked);

        // E no segundo seguinte ela sai do ar; ao falar de novo sem problema, volta sem ele
        host.Time.Advance(TimeSpan.FromSeconds(1));
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).Online.Should().BeFalse();
        host.Playback.Report(host.Venue, Position);
        var back = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        back.Online.Should().BeTrue();
        back.Problem.Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Pausar_guarda_a_hora_e_continuar_a_apaga()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);

        // Quando o bar pausa, então a situação traz a hora; o outro bar não muda
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);
        var paused = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        paused.Paused.Should().BeTrue();
        paused.PausedAt.Should().Be(host.Time.GetUtcNow());
        (await host.Playback.GetStatusAsync(host.OtherVenue, cancellationToken)).Paused.Should().BeFalse();

        // E quando continua, então a hora some
        await host.Playback.SetPausedAsync(host.Venue, paused: false, cancellationToken);
        var resumed = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        resumed.Paused.Should().BeFalse();
        resumed.PausedAt.Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Pular_encerra_a_que_toca_e_tira_da_pausa_e_pular_outra_nao_muda_nada()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música tocando, em pausa, e outra esperando
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        var guest = host.Guest(12);
        var playing = await host.RequestAsync(guest, songs[0], cancellationToken);
        var waiting = await host.RequestAsync(guest, songs[1], cancellationToken);
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);

        // Quando o pulo é de outra, então a que toca e a pausa continuam
        await host.Playback.SkipAsync(host.Venue, waiting.RequestId, cancellationToken);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Now!.RequestId.Should().Be(playing.RequestId);
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).Paused.Should().BeTrue();

        // Quando é da que toca, então ela acaba como pulada e a pausa acaba
        await host.Playback.SkipAsync(host.Venue, playing.RequestId, cancellationToken);
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).Paused.Should().BeFalse();
        var finished = (await host.Queue.ListFinishedAsync(guest, 10, cancellationToken)).Should().ContainSingle().Subject;
        finished.RequestId.Should().Be(playing.RequestId);
        finished.Reason.Should().Be(FinishReason.Skipped);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Conectar_outra_TV_encerra_a_anterior_deste_bar_e_a_pausa_continua()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma TV em cada bar, com este em pausa
        await using var host = new FakesHost(db);
        var old = await host.Playback.ConnectTvAsync(host.Venue, cancellationToken);
        var elsewhere = await host.Playback.ConnectTvAsync(host.OtherVenue, cancellationToken);
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);

        // Quando outra TV é conectada, então só a anterior deste bar deixa de valer
        var current = await host.Playback.ConnectTvAsync(host.Venue, cancellationToken);
        (await host.Playback.FindTvAsync(old.Token, cancellationToken)).Should().BeNull();
        (await host.Playback.FindTvAsync(current.Token, cancellationToken)).Should().Be(new TvIdentity(host.Venue));
        (await host.Playback.FindTvAsync(elsewhere.Token, cancellationToken)).Should().Be(new TvIdentity(host.OtherVenue));
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).Paused.Should().BeTrue();

        // E a nova vale por 365 dias
        current.ExpiresAt.Should().Be(host.Time.GetUtcNow() + TimeSpan.FromDays(365));
        host.Time.SetUtcNow(current.ExpiresAt);
        (await host.Playback.FindTvAsync(current.Token, cancellationToken)).Should().BeNull();
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).Connected.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Pausar_de_novo_na_mesma_noite_mantem_a_primeira_hora()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado a TV pausada há cinco minutos
        await using var host = new FakesHost(db);
        var firstPause = host.Time.GetUtcNow();
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);
        host.Time.Advance(TimeSpan.FromMinutes(5));

        // Quando pausam de novo, então vale a primeira hora
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);
        var status = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        status.Paused.Should().BeTrue();
        status.PausedAt.Should().Be(firstPause);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task TV_fora_do_ar_nao_mostra_problema()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma TV que contou um problema
        await using var host = new FakesHost(db);
        host.Playback.Report(host.Venue, Position, PlayerProblem.SoundBlocked);

        // Quando ela passa 16 segundos calada, então está fora do ar e o problema não aparece
        host.Time.Advance(TimeSpan.FromSeconds(16));
        var status = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        status.Online.Should().BeFalse();
        status.Problem.Should().BeNull();
    }
}
