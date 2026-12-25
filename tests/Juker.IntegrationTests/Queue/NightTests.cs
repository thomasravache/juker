using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class NightTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-11")]
    public async Task Na_virada_so_a_musica_que_toca_continua()
    {
        // Dado que a 7 ouviu uma música até as 05:00
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("Ouvida", "Tocando", "Esperando", "Nova da 7", "Nova da 9", "Nova da 12");
        var (seven, nine, twelve) = (host.Guest(7), host.Guest(9), host.Guest(12));
        host.MoveTo("04:55", day: 2);
        await host.RequestAsync(seven, songs[0]);
        await host.StartAsync(songs[0]);
        host.MoveTo("05:00", day: 2);
        await host.FinishNowAsync();

        // E, às 05:59, uma música tocando, um pedido esperando, a 12 bloqueada e os pedidos pausados
        host.MoveTo("05:58", day: 2);
        await host.RequestAsync(host.Guest(20), songs[1]);
        var playing = await host.StartAsync(songs[1]);
        await host.RequestAsync(host.Guest(20), songs[2]);
        await host.BlockAsync(12);
        await host.SetAcceptingAsync(false);
        host.MoveTo("05:59", day: 2);
        var before = await host.GetAsync();
        before.Next.Should().ContainSingle().Which.Media.Should().Be(songs[2]);
        before.AcceptingRequests.Should().BeFalse();
        (await host.IsBlockedAsync(12)).Should().BeTrue();
        (await host.ListFinishedAsync(seven)).Should().ContainSingle();

        // Quando dá 06:00, então só a que toca continua
        host.MoveTo("06:00", day: 2);
        var after = await host.GetAsync();
        after.Now.Should().Be(playing);
        after.Next.Should().BeEmpty();
        after.AcceptingRequests.Should().BeTrue();
        (await host.IsBlockedAsync(12)).Should().BeFalse();
        (await host.ListBlockedAsync()).Should().BeEmpty();
        (await host.ListFinishedAsync(seven)).Should().BeEmpty();
        (await host.StartAsync()).Should().Be(playing);
        await host.ShouldRefuseAsync(nine, songs[1], QueueErrors.PlayingNow);
        (await host.FinishAsync(playing.RequestId)).Should().BeTrue();
        (await host.StartAsync()).Should().BeNull("o pedido da noite passada não toca mais");

        // E ninguém começou música nesta noite: a 7 e a 9 entram na ordem em que pedem
        host.MoveTo("06:01", day: 2);
        await host.RequestAsync(seven, songs[3]);
        host.MoveTo("06:02", day: 2);
        await host.RequestAsync(nine, songs[4]);
        await host.RequestAsync(twelve, songs[5]);
        (await host.GetAsync()).Next.Select(item => item.Comanda).Should().Equal(7, 9, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-11")]
    public async Task O_que_valia_ontem_nao_atrapalha_a_noite_nova()
    {
        // Dado, ontem, a 12 com três esperando, a 40 bloqueada e os pedidos pausados
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C");
        var twelve = host.Guest(12);
        host.MoveTo("20:00");
        foreach (var song in songs)
        {
            await host.RequestAsync(twelve, song);
        }

        await host.BlockAsync(40);
        await host.SetAcceptingAsync(false);

        // Quando a noite vira, então a 12 tem as três vagas, e outra comanda pede uma música que esperava ontem
        host.MoveTo("20:00", day: 2);
        await host.RequestAsync(host.Guest(7), songs[2]);
        await host.RequestAsync(twelve, songs[0]);
        await host.RequestAsync(twelve, songs[1]);
        await host.RequestAsync(twelve, host.AddSong("D"));

        // E a mesma comanda e os pedidos podem ser bloqueados e pausados de novo
        (await host.BlockAsync(40)).IsSuccess.Should().BeTrue();
        await host.SetAcceptingAsync(false);
        (await host.ListBlockedAsync()).Should().Equal(40);
        (await host.GetAsync()).AcceptingRequests.Should().BeFalse();

        // E tirar tudo só alcança os pedidos desta noite
        await host.ClearAsync();
        (await host.ListFinishedAsync(twelve)).Should().HaveCount(3)
            .And.AllSatisfy(item => item.FinishedAt.Should().Be(QueueHost.At(2, "20:00")));
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-11")]
    public async Task Virada_mudada_no_meio_da_noite_nao_traz_o_que_nasceu_antes()
    {
        // Dado, às 02:00, um pedido da 7 feito nessa hora, a 12 bloqueada e os pedidos pausados
        await using var host = new QueueHost(db);
        host.MoveTo("02:00", day: 2);
        await host.RequestAsync(host.Guest(7), host.AddSong("Da madrugada"));
        await host.BlockAsync(12);
        await host.SetAcceptingAsync(false);
        (await host.GetAsync()).Next.Should().ContainSingle();
        (await host.IsBlockedAsync(12)).Should().BeTrue();

        // Quando a virada passa de 06:00 para 01:00
        host.SetRules(host.Rock, QueueHost.Rules with { NightCutoff = new TimeOnly(1, 0) });

        // Então tudo aquilo é da noite que acabou
        var queue = await host.GetAsync();
        queue.Next.Should().BeEmpty();
        queue.AcceptingRequests.Should().BeTrue();
        (await host.IsBlockedAsync(12)).Should().BeFalse();
        (await host.ListBlockedAsync()).Should().BeEmpty();
        await host.RequestAsync(host.Guest(12), host.AddSong("Da noite nova"));
    }

    [Theory]
    [InlineData("01:50", "18:00", FinishReason.Skipped)]
    [InlineData("05:58", "06:02", FinishReason.Played)]
    [Trait("Spec", "SPEC-0018:IT-11")]
    public async Task Musica_que_atravessa_a_virada_nao_aparece_para_a_comanda_da_noite_nova(string start, string end, FinishReason reason)
    {
        // Dado uma música da 12 que começou antes da virada e só acaba depois dela
        await using var host = new QueueHost(db);
        var (crossing, wanted) = (host.AddSong("Atravessa a virada"), host.AddSong("Da noite nova"));
        host.MoveTo(start, day: 2);
        await host.RequestAsync(host.Guest(12), crossing);
        await host.StartAsync(crossing);
        host.MoveTo(end, day: 2);
        await host.FinishNowAsync(reason);

        // Então quem usa a comanda 12 na noite nova não a vê
        var twelve = host.Guest(12);
        (await host.ListFinishedAsync(twelve)).Should().BeEmpty("o pedido é da noite que passou");

        // E, quando um pedido desta noite acaba, só ele aparece
        var request = await host.RequestAsync(twelve, wanted);
        await host.StartAsync(wanted);
        host.Advance(minutes: 3);
        await host.FinishNowAsync();
        (await host.ListFinishedAsync(twelve)).Should().Equal(new FinishedItem(request.RequestId, wanted, FinishReason.Played, host.Now));
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-11")]
    public async Task Virada_que_volta_atras_devolve_a_cada_comanda_o_proprio_pedido_da_mesma_musica()
    {
        // Dado, às 02:00, o pedido da 7 e, com a virada mudada para 01:00, o da 9 para a mesma música, já em outra noite
        await using var host = new QueueHost(db);
        var song = host.AddSong("Das duas");
        var (seven, nine) = (host.Guest(7), host.Guest(9));
        var earlier = QueueHost.Rules with { NightCutoff = new TimeOnly(1, 0) };
        host.MoveTo("02:00", day: 2);
        var first = await host.RequestAsync(seven, song);
        host.SetRules(host.Rock, earlier);
        var second = await host.RequestAsync(nine, song);
        second.RequestId.Should().NotBe(first.RequestId);

        // Quando a virada volta para 06:00, então só o da 7 espera, e ela recebe o próprio pedido
        host.SetRules(host.Rock, QueueHost.Rules);
        (await host.RequestAsync(seven, song)).Should().Be(first);
        await host.ShouldRefuseAsync(nine, song, QueueErrors.RequestedByOther);

        // E, na noite em que o da 9 espera, é ela que recebe o próprio
        host.MoveTo("06:00", day: 2);
        (await host.RequestAsync(nine, song)).Should().Be(second);
        await host.ShouldRefuseAsync(seven, song, QueueErrors.RequestedByOther);
        (await host.GetAsync()).Next.Should().Equal(second);
    }
}
