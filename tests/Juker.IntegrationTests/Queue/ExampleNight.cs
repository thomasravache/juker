using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Queue;

/// <summary>A noite de exemplo da SPEC-0039 no Bar do Rock, refeita na ordem das horas, com os módulos de verdade.</summary>
internal sealed class ExampleNight
{
    public static readonly DateOnly Night = new(2030, 1, 1);

    private readonly List<GuestIdentity> _guests = [];
    private readonly GuestSite _site;
    private QueueItem? _last;

    private ExampleNight(GuestSite site) => _site = site;

    /// <summary>Todos os aparelhos que entraram.</summary>
    public IEnumerable<Guid> Devices => _guests.Select(guest => guest.DeviceId);

    /// <summary>Refaz a noite até as 20:17:00, com "Pense em Mim" tocando.</summary>
    public static async Task<ExampleNight> PlayAsync(GuestSite site)
    {
        var night = new ExampleNight(site);
        await night.PlayAsync();
        return night;
    }

    /// <summary>Às 20:20:00, "Pense em Mim" toca até o fim.</summary>
    public async Task FinishAsync()
    {
        _last.Should().NotBeNull();
        await FinishAsync("20:20:00", _last, FinishReason.Played);
    }

    /// <summary>Um aparelho novo entra com esta comanda, agora, com o código da TV.</summary>
    public async Task<GuestIdentity> EnterAsync(int comanda, VenueInfo? venue = null)
    {
        var bar = venue ?? _site.Rock;
        var attempt = new EntryAttempt(bar.Id, comanda, (await _site.PinAsync(bar)).Code, Guid.NewGuid(), GuestSite.Network);
        var entered = await _site.CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.EnterAsync(attempt, ct));
        entered.Error.Should().BeNull("a comanda {0} tem de entrar", comanda);
        _guests.Add(entered.Value.Guest);
        return entered.Value.Guest;
    }

    /// <summary>Quem entrou pede esta música, agora, e tem de ser aceito.</summary>
    public async Task<QueueItem> RequestAsync(GuestIdentity guest, string title)
    {
        var song = await _site.SongAsync(title);
        var request = await _site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.AddAsync(guest, song.MediaId, ct));
        request.Error.Should().BeNull("a comanda {0} tem de conseguir pedir {1}", guest.Comanda, title);
        return request.Value;
    }

    public Task<NightSummary> SummaryAsync(DateOnly? night) =>
        _site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.GetNightSummaryAsync(_site.Rock.Id, night, ct));

    public Task<int> CountComandasAsync() =>
        _site.CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.CountComandasAsync(_site.Rock.Id, Night, ct));

    public Task<IReadOnlyList<SearchMiss>> MissesAsync() => _site.Factory.ListSearchMissesAsync(_site.Rock, Night);

    /// <summary>Adianta o relógio até esta hora de São Paulo.</summary>
    public void MoveTo(string hour, int day = 1) => _site.Factory.Time.SetUtcNow(QueueHost.At(day, hour));

    private async Task PlayAsync()
    {
        await _site.ImportAsync(
        [
            new SheetSong("Garçom", "4:00", House: true, Artist: "Reginaldo Rossi"),
            new SheetSong("Sozinho", "4:00", House: true, Artist: "Caetano Veloso"),
            new SheetSong("Evidências", "4:38", Artist: "Chitãozinho & Xororó"),
            new SheetSong("Boate Azul", "4:40", Artist: "Bruno & Marrone"),
            new SheetSong("Fio de Cabelo", "3:20", Artist: "Chitãozinho & Xororó"),
            new SheetSong("Telefone Mudo", "3:30", Artist: "Trio Parada Dura"),
            new SheetSong("Pense em Mim", "3:10", Artist: "Leandro & Leonardo"),
        ]);

        MoveTo("19:50:00");
        var twelve = await EnterAsync(12);
        var seven = await EnterAsync(7);
        await EnterAsync(7);
        await EnterAsync(30);

        MoveTo("19:55:00");
        (await _site.Factory.SearchAsync(_site.Rock, "Legião Urbana")).Should().BeEmpty();
        (await _site.Factory.SearchAsync(_site.Rock, "legiao urbana!")).Should().BeEmpty();
        (await _site.Factory.SearchAsync(_site.Rock, "Raça Negra", karaokeOnly: true)).Should().BeEmpty();

        var house = await StartAsync("20:00:00", "Garçom");
        MoveTo("20:01:00");
        var removed = await RequestAsync(twelve, "Evidências");
        MoveTo("20:01:20");
        (await _site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.RemoveAsync(_site.Rock.Id, removed.RequestId, ct)))
            .Error.Should().BeNull();
        MoveTo("20:01:30");
        await RequestAsync(twelve, "Boate Azul");
        MoveTo("20:02:00");
        await RequestAsync(seven, "Evidências");
        MoveTo("20:02:30");
        await RequestAsync(seven, "Fio de Cabelo");
        MoveTo("20:03:00");
        var regretted = await RequestAsync(twelve, "Telefone Mudo");
        MoveTo("20:03:20");
        await _site.RemoveOwnAsync(regretted);
        await FinishAsync("20:04:00", house, FinishReason.Played);

        await PlaySongAsync("20:04:05", "Boate Azul", "20:08:45", FinishReason.Played);
        await PlaySongAsync("20:09:00", "Evidências", "20:10:00", FinishReason.Skipped);
        await PlaySongAsync("20:10:02", "Fio de Cabelo", "20:10:14", FinishReason.Failed);
        house = await StartAsync("20:12:40", "Sozinho");
        MoveTo("20:13:00");
        await RequestAsync(seven, "Pense em Mim");
        await FinishAsync("20:16:40", house, FinishReason.Played);
        _last = await StartAsync("20:16:50", "Pense em Mim");
        MoveTo("20:17:00");
    }

    private async Task PlaySongAsync(string start, string title, string end, FinishReason reason) =>
        await FinishAsync(end, await StartAsync(start, title), reason);

    private async Task<QueueItem> StartAsync(string hour, string title)
    {
        MoveTo(hour);
        var started = await _site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.StartAsync(_site.Rock.Id, houseFirst: false, ct));
        started.Should().NotBeNull("às {0} começa {1}", hour, title);
        started.Media.Title.Should().Be(title, "é a vez dela às {0}", hour);
        return started;
    }

    private async Task FinishAsync(string hour, QueueItem song, FinishReason reason)
    {
        MoveTo(hour);
        (await _site.CallAsync((IQueueModule queue, CancellationToken ct) => queue.FinishAsync(_site.Rock.Id, song.RequestId, reason, ct)))
            .Should().BeTrue("{0} estava tocando", song.Media.Title);
    }
}
