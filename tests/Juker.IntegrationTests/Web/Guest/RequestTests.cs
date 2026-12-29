using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>"Pedir", com a fila de verdade: o que entra, de quem é, e cada recusa (SPEC-0024, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class RequestTests(PostgresFixture db)
{
    // Cada recusa: o que o bar tem de estranho e a música que a comanda 12 tenta pedir.
    private static readonly Dictionary<string, (Error Error, Func<GuestSite, GuestPhone, Task<object?>> Arrange)> Refusals = new(StringComparer.Ordinal)
    {
        ["pedidos pausados"] = Because(QueueErrors.RequestsPaused, async (site, _) =>
        {
            await site.AcceptRequestsAsync(false);
            return await IdOfAsync(site, "Evidências");
        }),
        ["comanda bloqueada"] = Because(QueueErrors.ComandaBlocked, async (site, _) =>
        {
            await site.BlockAsync(12);
            return await IdOfAsync(site, "Evidências");
        }),
        ["música que não existe"] = Because(QueueErrors.MediaNotFound, (_, _) => Task.FromResult<object?>(Guid.NewGuid())),
        ["mediaId malformado"] = Because(QueueErrors.MediaNotFound, (_, _) => Task.FromResult<object?>("abc")),
        ["mediaId vazio"] = Because(QueueErrors.MediaNotFound, (_, _) => Task.FromResult<object?>("")),
        ["sem mediaId"] = Because(QueueErrors.MediaNotFound, (_, _) => Task.FromResult<object?>(null)),
        ["vetada"] = Because(QueueErrors.MediaUnavailable, async (site, _) =>
        {
            var id = await IdOfAsync(site, "Evidências");
            await site.Factory.SetBannedAsync(site.Rock, (Guid)id!, banned: true);
            return id;
        }),
        ["de 11 min"] = Because(QueueErrors.MediaTooLong, async (site, _) =>
            (await site.Factory.GetPlaylistAsync(site.Rock)).Single(song => song.Duration > TimeSpan.FromMinutes(10)).MediaId),
        ["esperando por outra comanda"] = Because(QueueErrors.RequestedByOther, async (site, _) =>
            (await site.RequestAsync(7, "Evidências")).Media.MediaId),
        ["tocando agora"] = Because(QueueErrors.PlayingNow, async (site, _) =>
        {
            var playing = await site.RequestAsync(7, "Evidências");
            using var tv = await site.ConnectTvAsync();
            await tv.IdleAsync();
            return playing.Media.MediaId;
        }),
        ["tocada há pouco"] = Because(QueueErrors.RecentlyPlayed, async (site, _) =>
        {
            var played = await site.RequestAsync(7, "Evidências");
            using var tv = await site.ConnectTvAsync();
            await tv.IdleAsync();
            site.Factory.Time.Advance(TimeSpan.FromMinutes(3));
            await tv.EndAsync(played.RequestId);
            return played.Media.MediaId;
        }),
        ["4ª da comanda"] = Because(QueueErrors.ComandaLimit("3 músicas"), async (site, phone) =>
        {
            await site.RequestAsync(12, "Boate Azul", phone.Device);
            await site.RequestAsync(12, "Fio de Cabelo", phone.Device);
            await site.RequestAsync(12, "Pense em Mim", Guid.NewGuid());
            return await IdOfAsync(site, "Evidências");
        }),
    };

    public static TheoryData<string> Reasons => [.. Refusals.Keys];

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-05")]
    public async Task O_mesmo_pedido_duas_vezes_vira_um_da_comanda_e_do_aparelho_da_sessao()
    {
        // Dado a comanda 12 dentro do bar
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var song = await IdOfAsync(site, "Evidências");

        // Quando ela pede duas vezes, a segunda dizendo ser outra comanda e outro aparelho
        var first = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song!), ("q", "evidencias"));
        var second = await phone.SendAsync(
            "/b/rock/pedidos", ("mediaId", song!), ("q", "evidencias"), ("comanda", 7), ("deviceId", Guid.NewGuid()), ("DeviceId", Guid.NewGuid()));

        // Então há um pedido só, dela e deste aparelho
        var request = (await site.QueueAsync()).Next.Should().ContainSingle().Subject;
        (request.Comanda, request.DeviceId, request.Media.Title).Should().Be((12, phone.Device, "Evidências"));
        var address = $"/b/rock/fila?novo={request.RequestId}";
        first.ShouldGoTo(address);
        second.ShouldGoTo(address);

        // E a fila diz o lugar dele
        var queue = (await phone.GetAsync(address)).ShouldBeOk();
        queue.Text.Should().Contain("Pedido feito! É a 1ª da fila.");
        queue.Rows(GuestTexts.Mine).Should().ContainSingle().Which.Should().Contain("Evidências");
        queue.Rows(GuestTexts.Next).Should().ContainSingle().Which.Should().ContainAll("Evidências", "Comanda 12");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-05")]
    public async Task A_comanda_do_formulario_nao_vale_nem_no_primeiro_pedido()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);

        await phone.SendAsync(
            "/b/rock/pedidos?comanda=7&deviceId=" + Guid.NewGuid(),
            ("mediaId", (await IdOfAsync(site, "Evidências"))!), ("comanda", 7), ("deviceId", Guid.NewGuid()));

        var request = (await site.QueueAsync()).Next.Should().ContainSingle().Subject;
        (request.Comanda, request.DeviceId).Should().Be((12, phone.Device));
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    [Trait("Spec", "SPEC-0024:IT-06")]
    [Trait("Spec", "SPEC-0041:CH-01")]
    public async Task Pedido_recusado_mostra_o_texto_do_modulo_na_mesma_busca_e_a_fila_fica_igual(string reason)
    {
        // Dado a busca "evidencias" na tela e o motivo da recusa
        await using var site = await GuestSite.OpenAsync(db);
        await site.ImportAsync(
        [
            new SheetSong("Evidências"), new SheetSong("Evidências acústica"), new SheetSong("Evidências sem fim", "11:00", House: true),
            new SheetSong("Boate Azul"), new SheetSong("Fio de Cabelo"), new SheetSong("Pense em Mim"), new SheetSong("Tempo Perdido"),
        ]);
        using var phone = await site.EnterAsync(12);
        var (error, arrange) = Refusals[reason];
        var song = await arrange(site, phone);
        var queue = await site.ReadQueueAsync();
        var search = (await phone.GetAsync("/b/rock/buscar?q=evidencias")).ShouldBeOk();
        search.Songs.Should().NotBeEmpty();

        // Quando a comanda 12 pede
        var refused = song is null
            ? await phone.SendAsync("/b/rock/pedidos", ("q", "evidencias"))
            : await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), ("q", "evidencias"));

        // Então a mesma busca volta, com o texto do módulo
        refused.ShouldRefuse(error.Message);
        refused.Songs.Should().Equal(search.Songs);
        refused.ValuesOf("q").Should().Contain("evidencias");
        refused.Text.IndexOf(error.Message, StringComparison.Ordinal)
            .Should().BeLessThan(refused.Text.IndexOf("Buscar música ou artista", StringComparison.Ordinal), "o erro fica no alto");
        (await site.ReadQueueAsync()).Should().Equal(queue);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-06")]
    public async Task Pedido_recusado_nas_sugestoes_volta_para_as_sugestoes()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"], house: ["Tempo Perdido"]);
        using var phone = await site.EnterAsync(12);
        await site.AcceptRequestsAsync(false);

        var refused = await phone.SendAsync("/b/rock/pedidos", ("mediaId", (await IdOfAsync(site, "Tempo Perdido"))!));

        // O erro fica no lugar da faixa, que diria o mesmo texto (SPEC-0049)
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts.Should().Contain(QueueErrors.RequestsPaused.Message);
        refused.Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Tempo Perdido").And.Contain("Pedir");
    }

    private static (Error Error, Func<GuestSite, GuestPhone, Task<object?>> Arrange) Because(
        Error error, Func<GuestSite, GuestPhone, Task<object?>> arrange) => (error, arrange);

    private static async Task<object?> IdOfAsync(GuestSite site, string title) => (await site.SongAsync(title)).MediaId;
}
