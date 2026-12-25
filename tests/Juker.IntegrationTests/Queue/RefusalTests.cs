using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>A tabela "Pedir" da SPEC-0018: cada motivo sozinho e cada par que pode acontecer junto.</summary>
[Trait("Category", "Integration")]
public sealed class RefusalTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Bar_que_parou_de_receber_recusa_o_pedido_antes_de_qualquer_outro_motivo()
    {
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C", "D");
        var twelve = host.Guest(12);
        foreach (var song in songs[..3])
        {
            await host.RequestAsync(twelve, song);
        }

        await host.BlockAsync(40);

        // Quando o bar para de receber
        await host.SetAcceptingAsync(false);

        // Então o motivo é a pausa, sozinho ou junto com outro
        await host.ShouldRefuseAsync(host.Guest(7), songs[3], QueueErrors.RequestsPaused);
        await host.ShouldRefuseAsync(host.Guest(40), songs[3], QueueErrors.RequestsPaused);
        await host.ShouldRefuseAsync(host.Guest(7), Guid.NewGuid(), QueueErrors.RequestsPaused);
        await host.ShouldRefuseAsync(twelve, songs[3], QueueErrors.RequestsPaused);
        await host.ShouldRefuseAsync(host.Guest(7), songs[0], QueueErrors.RequestsPaused);

        // E nem o próprio pedido, repetido, volta
        await host.ShouldRefuseAsync(twelve, songs[0], QueueErrors.RequestsPaused);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Comanda_bloqueada_e_recusada_antes_de_olhar_a_musica()
    {
        await using var host = new QueueHost(db);
        var (free, playing) = (host.AddSong("Livre"), host.AddSong("Tocando"));
        await host.RequestAsync(host.Guest(7), playing);
        await host.StartAsync(playing);
        (await host.BlockAsync(12)).IsSuccess.Should().BeTrue();

        await host.ShouldRefuseAsync(host.Guest(12), free, QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(host.Guest(12), Guid.NewGuid(), QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(host.Guest(12), host.AddSong("Fora do ar", playable: false), QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(host.Guest(12), host.AddSong("Longa", "10:01"), QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(host.Guest(12), playing, QueueErrors.ComandaBlocked);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Musica_que_nao_existe_nao_toca_ou_passa_de_dez_minutos_e_recusada()
    {
        await using var host = new QueueHost(db);
        var twelve = host.Guest(12);
        await host.RequestAsync(host.Guest(7), host.AddSong("Outra"));

        await host.ShouldRefuseAsync(twelve, Guid.NewGuid(), QueueErrors.MediaNotFound);
        await host.ShouldRefuseAsync(twelve, host.AddSong("Fora do ar", playable: false), QueueErrors.MediaUnavailable);
        await host.ShouldRefuseAsync(twelve, host.AddSong("10:01", "10:01"), QueueErrors.MediaTooLong);

        // A que não toca e também é longa: vale que não toca
        await host.ShouldRefuseAsync(twelve, host.AddSong("Fora do ar e longa", "10:01", playable: false), QueueErrors.MediaUnavailable);

        // E a de 10:00 é aceita
        (await host.RequestAsync(twelve, host.AddSong("10:00", "10:00"))).Position.Should().Be(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Motivo_da_musica_vale_antes_de_devolver_o_proprio_pedido()
    {
        // Dado duas músicas de 9 minutos que a 12 já espera
        await using var host = new QueueHost(db);
        var twelve = host.Guest(12);
        var (vetoed, longer) = (host.AddSong("Vetada", "9:00"), host.AddSong("Longa", "9:00"));
        await host.RequestAsync(twelve, vetoed);
        await host.RequestAsync(twelve, longer);

        // Quando o bar veta uma e passa a aceitar só até 8 minutos, então repetir o pedido é recusado, e os dois continuam na fila
        await host.Catalog.SetBannedAsync(host.Rock, vetoed.MediaId, banned: true, TestContext.Current.CancellationToken);
        host.SetRules(host.Rock, QueueHost.Rules with { MaxVideoDuration = TimeSpan.FromMinutes(8) });
        await host.ShouldRefuseAsync(twelve, vetoed, QueueErrors.MediaUnavailable);
        await host.ShouldRefuseAsync(twelve, longer, QueueErrors.MediaTooLong);
        (await host.GetAsync()).Next.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Musica_que_toca_agora_e_recusada_seja_de_comanda_ou_da_casa()
    {
        await using var host = new QueueHost(db);
        var (requested, house) = (host.AddSong("Pedida"), host.AddSong("Da casa"));
        host.SetHousePlaylist(host.Rock, house);

        // Dado uma música tocando pela 7, então nem a 12 nem a própria 7 pedem de novo
        var seven = host.Guest(7);
        await host.RequestAsync(seven, requested);
        await host.StartAsync(requested);
        await host.ShouldRefuseAsync(host.Guest(12), requested, QueueErrors.PlayingNow);
        await host.ShouldRefuseAsync(seven, requested, QueueErrors.PlayingNow);

        // E a mesma coisa com a que a casa toca
        await host.FinishNowAsync();
        await host.StartAsync(house);
        await host.ShouldRefuseAsync(host.Guest(12), house, QueueErrors.PlayingNow);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Musica_que_a_casa_toca_e_outra_comanda_espera_esta_tocando_agora()
    {
        // Dado uma música que a 7 espera e a casa começou
        await using var host = new QueueHost(db);
        var song = host.AddSong("Dos dois");
        host.SetHousePlaylist(host.Rock, song);
        var seven = host.Guest(7);
        var request = await host.RequestAsync(seven, song);
        (await host.StartAsync(song, houseFirst: true)).Comanda.Should().BeNull();

        // Então para a 12 ela está tocando, e a 7 recebe o pedido que já tinha
        await host.ShouldRefuseAsync(host.Guest(12), song, QueueErrors.PlayingNow);
        (await host.RequestAsync(seven, song)).Should().Be(request);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Musica_tocada_ha_pouco_que_a_casa_repete_esta_tocando_agora()
    {
        // Dado uma música que a 7 acabou de ouvir e que a casa começou de novo
        await using var host = new QueueHost(db);
        var song = host.AddSong("Repetida");
        host.SetHousePlaylist(host.Rock, song);
        await host.RequestAsync(host.Guest(7), song);
        await host.StartAsync(song);
        await host.FinishNowAsync();
        await host.ShouldRefuseAsync(host.Guest(12), song, QueueErrors.RecentlyPlayed);
        await host.StartAsync(song);

        await host.ShouldRefuseAsync(host.Guest(12), song, QueueErrors.PlayingNow);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Musica_que_espera_vale_antes_da_que_passou_ha_pouco()
    {
        // Dado uma música que a 9 acabou de ouvir e que a 7 pediu quando o bar não tinha janela de repetição
        await using var host = new QueueHost(db);
        var song = host.AddSong("Repetida");
        await host.RequestAsync(host.Guest(9), song);
        await host.StartAsync(song);
        await host.FinishNowAsync();
        host.SetRules(host.Rock, QueueHost.Rules with { RepeatWindow = TimeSpan.Zero });
        var seven = host.Guest(7);
        var request = await host.RequestAsync(seven, song);

        // Quando a janela volta, então para a 12 ela está na fila, e a 7 recebe o pedido que já tinha
        host.SetRules(host.Rock, QueueHost.Rules);
        await host.ShouldRefuseAsync(host.Guest(12), song, QueueErrors.RequestedByOther);
        (await host.RequestAsync(seven, song)).Should().Be(request);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Quarta_musica_da_comanda_e_recusada_em_qualquer_aparelho()
    {
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C", "D");
        var phone = host.Guest(12);
        await host.RequestAsync(phone, songs[0]);
        await host.RequestAsync(phone, songs[1]);
        await host.RequestAsync(host.Guest(12), songs[2]);

        // Quando o segundo aparelho pede a quarta, então é recusado; outra comanda pede
        await host.ShouldRefuseAsync(host.Guest(12), songs[3], QueueErrors.ComandaLimit("3 músicas"));

        // E, se o bar baixa o limite, o texto diz quantas esperam, e não o limite
        host.SetRules(host.Rock, QueueHost.Rules with { MaxPendingPerComanda = 2 });
        await host.ShouldRefuseAsync(phone, songs[3], QueueErrors.ComandaLimit("3 músicas"));
        await host.RequestAsync(host.Guest(7), songs[3]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Com_limite_de_uma_o_texto_vai_para_o_singular()
    {
        await using var host = new QueueHost(db);
        host.SetRules(host.Rock, QueueHost.Rules with { MaxPendingPerComanda = 1 });
        var songs = host.AddSongs("A", "B");
        await host.RequestAsync(host.Guest(12), songs[0]);

        await host.ShouldRefuseAsync(host.Guest(12), songs[1], QueueErrors.ComandaLimit("1 música"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-03")]
    public async Task Comanda_no_limite_recebe_antes_o_motivo_da_musica()
    {
        await using var host = new QueueHost(db);

        // Dado uma música que a 9 acabou de ouvir, uma tocando pela 8 e uma que a 7 espera
        var (heard, playing, waiting) = (host.AddSong("Ouvida"), host.AddSong("Tocando"), host.AddSong("Esperando"));
        await host.RequestAsync(host.Guest(9), heard);
        await host.StartAsync(heard);
        await host.FinishNowAsync();
        await host.RequestAsync(host.Guest(8), playing);
        await host.StartAsync(playing);
        await host.RequestAsync(host.Guest(7), waiting);

        // E a 12 com três esperando
        var twelve = host.Guest(12);
        foreach (var song in host.AddSongs("A", "B", "C"))
        {
            await host.RequestAsync(twelve, song);
        }

        // Então cada música volta com o motivo dela, e só a que não tem nenhum chega ao limite
        await host.ShouldRefuseAsync(twelve, Guid.NewGuid(), QueueErrors.MediaNotFound);
        await host.ShouldRefuseAsync(twelve, host.AddSong("Fora do ar", playable: false), QueueErrors.MediaUnavailable);
        await host.ShouldRefuseAsync(twelve, host.AddSong("Longa", "10:01"), QueueErrors.MediaTooLong);
        await host.ShouldRefuseAsync(twelve, playing, QueueErrors.PlayingNow);
        await host.ShouldRefuseAsync(twelve, waiting, QueueErrors.RequestedByOther);
        await host.ShouldRefuseAsync(twelve, heard, QueueErrors.RecentlyPlayed);
        await host.ShouldRefuseAsync(twelve, host.AddSong("Livre"), QueueErrors.ComandaLimit("3 músicas"));
    }
}
