using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>O que um aparelho pediu no bar, com os módulos de verdade (SPEC-0041, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class DeviceSongsTests(PostgresFixture db)
{
    private static readonly Guid Mine = Guid.Parse("0d1f6a52-7c1b-4e0e-9a55-3b7e6c2f9a10");
    private static readonly Guid Friend = Guid.Parse("c4b8e2d7-15f3-4a6c-8d29-60a1f7be4d33");

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-01")]
    public async Task A_musica_repetida_vem_uma_vez_com_os_dados_e_a_hora_do_pedido_mais_novo()
    {
        // Dado A e B pedidas, com o título das duas trocado no catálogo depois
        await using var site = await GuestSite.OpenAsync(db);
        await ImportPairAsync(site, "Evidências", "Boate Azul");
        await RequestAndRemoveAsync(site, "Evidências");
        var second = await RequestAndRemoveAsync(site, "Boate Azul");
        await ImportPairAsync(site, "Evidências (Ao Vivo)", "Boate Azul (Ao Vivo)");

        // Quando o aparelho pede A de novo
        await RequestAndRemoveAsync(site, "Evidências (Ao Vivo)");

        // Então A é a primeira, com o título novo, e B fica como estava no pedido dela
        (await ListAsync(site)).Should().Equal(await site.SongAsync("Evidências (Ao Vivo)"), second.Media);
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-01")]
    public async Task Todo_pedido_entra_esteja_como_estiver()
    {
        // Dado sete músicas do aparelho, uma em cada situação
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Tocada", "Pulada", "Falhou", "Tirada pelo bar", "Tirada por mim", "Tocando", "Esperando"]);
        await PlayAsync(site, "Tocada", FinishReason.Played);
        await PlayAsync(site, "Pulada", FinishReason.Skipped);
        await PlayAsync(site, "Falhou", FinishReason.Failed);
        var removed = await RequestAsync(site, "Tirada pelo bar");
        (await site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.RemoveAsync(site.Rock.Id, removed.RequestId, ct)))
            .Error.Should().BeNull();
        await RequestAndRemoveAsync(site, "Tirada por mim");
        await PlayAsync(site, "Tocando", end: null);
        await RequestAsync(site, "Esperando");

        // Então as sete aparecem, a pedida por último primeiro
        Titles(await ListAsync(site)).Should()
            .Equal("Esperando", "Tocando", "Tirada por mim", "Tirada pelo bar", "Falhou", "Pulada", "Tocada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-01")]
    public async Task Com_mais_musicas_que_o_limite_vem_as_mais_recentes()
    {
        // Dado 51 músicas diferentes, pedidas uma por minuto
        await using var site = await GuestSite.OpenAsync(db);
        string[] titles = [.. Enumerable.Range(1, 51).Select(number => string.Create(CultureInfo.InvariantCulture, $"Canção {number:D2}"))];
        await site.AddSongsAsync(titles);
        foreach (var title in titles)
        {
            await RequestAndRemoveAsync(site, title);
        }

        // Então a primeira de todas fica de fora
        Titles(await ListAsync(site, limit: 50)).Should().Equal(titles.Skip(1).Reverse());
        Titles(await ListAsync(site, limit: 2)).Should().Equal("Canção 51", "Canção 50");
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-02")]
    public async Task Vem_so_o_que_este_aparelho_pediu_neste_bar_ha_no_maximo_30_dias()
    {
        // Dado um pedido do aparelho no dia 1º e, dois dias depois, um com a comanda 30, que ainda esperava quando a noite virou
        await using var site = await GuestSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        await site.AddSongsAsync(["Antiga", "Recente", "Do amigo"]);
        await site.AddSongsAsync(["No samba"], venue: samba);
        await RequestAndRemoveAsync(site, "Antiga");
        site.Factory.Time.Advance(TimeSpan.FromDays(2));
        await site.RequestAsync(30, "Recente", Mine);
        Titles(await ListAsync(site)).Should().Equal("Recente", "Antiga");

        // E, 29 dias depois, sem limpeza, um dele no samba e um de outro aparelho da comanda 12
        site.Factory.Time.Advance(TimeSpan.FromDays(29));
        await site.RequestAsync(12, "No samba", Mine, samba);
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        await site.RequestAsync(12, "Do amigo", Friend);

        // Quando ele entra hoje com a comanda 12, então vem só o de 29 dias
        Titles(await ListAsync(site)).Should().Equal("Recente");

        // E o outro aparelho e o outro bar têm só o que é deles
        Titles(await ListAsync(site, device: Friend)).Should().Equal("Do amigo");
        Titles(await ListAsync(site, venue: samba)).Should().Equal("No samba");
        (await ListAsync(site, device: Guid.NewGuid())).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-02")]
    public async Task O_pedido_de_30_dias_exatos_entra_e_um_segundo_depois_nao()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        await RequestAndRemoveAsync(site, "Evidências");

        site.Factory.Time.Advance(TimeSpan.FromDays(30));
        Titles(await ListAsync(site)).Should().Equal("Evidências");

        site.Factory.Time.Advance(TimeSpan.FromSeconds(1));
        (await ListAsync(site)).Should().BeEmpty();
    }

    // O mesmo par de vídeos, com estes títulos: importar de novo muda a música que já existe.
    private static Task<string> ImportPairAsync(GuestSite site, string first, string second) => site.Factory.ImportAsync(
        CatalogShortcuts.Sheet($"{first};Banda Juker;clipe;abcDEF123_-;4:38;", $"{second};Banda Juker;clipe;kar4OKEvid0;4:41;"), site.Rock.Slug);

    private static async Task<IReadOnlyList<MediaItem>> ListAsync(GuestSite site, int limit = 50, Guid? device = null, VenueInfo? venue = null)
    {
        var guest = await site.GuestAsync(12, device ?? Mine, venue);
        return await site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.ListByDeviceAsync(guest, limit, ct));
    }

    private static IEnumerable<string> Titles(IEnumerable<MediaItem> songs) => songs.Select(song => song.Title);

    /// <summary>Um pedido da comanda 12 por este aparelho, um minuto depois do anterior.</summary>
    private static Task<QueueItem> RequestAsync(GuestSite site, string title)
    {
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        return site.RequestAsync(12, title, Mine);
    }

    private static async Task<QueueItem> RequestAndRemoveAsync(GuestSite site, string title)
    {
        var request = await RequestAsync(site, title);
        await site.RemoveOwnAsync(request);
        return request;
    }

    /// <summary>Pede e faz tocar; sem fim, continua tocando.</summary>
    private static async Task PlayAsync(GuestSite site, string title, FinishReason? end)
    {
        var request = await RequestAsync(site, title);
        var playing = await site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.StartAsync(site.Rock.Id, houseFirst: false, ct));
        playing!.RequestId.Should().Be(request.RequestId);
        if (end is { } reason)
        {
            (await site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.FinishAsync(site.Rock.Id, request.RequestId, reason, ct)))
                .Should().BeTrue();
        }
    }
}
