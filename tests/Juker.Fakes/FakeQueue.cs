using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Fila em memória, por ordem de chegada (a ordem justa é da SPEC-0018, e o que os votos mudam nela, da SPEC-0019).</summary>
/// <remarks>
/// Recusa pedido com os pedidos pausados, de comanda bloqueada e de música que não existe ou não toca. As outras recusas
/// (limite por comanda, duração, repetição, música que outra comanda já pediu) também são da SPEC-0018.
/// </remarks>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Nome do contrato (SPEC-0032, seção 6).")]
public sealed class FakeQueue(TimeProvider time, IServiceScopeFactory scopes) : IQueueModule, IDisposable
{
    private const int MaxVotedOut = 5;

    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private static readonly Error ComandaBlocked = new(
        "COMANDA_BLOCKED",
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
        ErrorType.Forbidden);

    private static readonly Error RequestNotFound = new("REQUEST_NOT_FOUND", "Esse pedido não existe.", ErrorType.NotFound);

    private static readonly Error NotWaiting = new("NOT_WAITING", "Essa música não está mais esperando.", ErrorType.Conflict);

    // Uma operação por vez, também enquanto pergunta a outro módulo: dois StartAsync juntos começam uma música só.
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<VenueId, VenueQueue> _queues = [];
    private readonly ConcurrentDictionary<(VenueId Venue, DateOnly Night), NightSummary> _summaries = [];

    /// <summary>Define o resumo da noite dele neste bar. O dublê não conta nada sozinho.</summary>
    public void SetNightSummary(VenueId venue, NightSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        _summaries[(venue, summary.Night)] = summary;
    }

    public Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken) =>
        WithQueueAsync(venue, queue => new QueueSnapshot(queue.Now, queue.Next(), queue.PausedAt is null), cancellationToken);

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        return WithQueueAsync(
            guest.Venue,
            async (queue, modules) =>
            {
                if (queue.PausedAt is not null)
                {
                    return Refuse("REQUESTS_PAUSED", "O bar pausou os pedidos por enquanto.", ErrorType.Forbidden);
                }

                // Opcional: há teste que troca só a fila, sem bloqueio de comanda registrado.
                if (modules.GetService<IComandaBlocks>() is { } blocks && await blocks.IsBlockedAsync(guest.Venue, guest.Comanda, cancellationToken))
                {
                    return Result<QueueItem>.Failure(ComandaBlocked);
                }

                var media = await modules.GetRequiredService<ICatalogModule>().FindAsync(guest.Venue, mediaId, cancellationToken);
                if (media is null)
                {
                    return Refuse("MEDIA_NOT_FOUND", "Não achamos essa música.", ErrorType.NotFound);
                }

                if (!media.Playable)
                {
                    return Refuse("MEDIA_UNAVAILABLE", "Essa música não está disponível agora.", ErrorType.BusinessRule);
                }

                var request = queue.Waiting.Find(item => item.Comanda == guest.Comanda && item.Media.MediaId == mediaId);
                if (request is null)
                {
                    request = NewItem(media) with { Comanda = guest.Comanda, DeviceId = guest.DeviceId };
                    queue.Waiting.Add(request);
                    queue.Requested.Add(request);
                }

                return Result<QueueItem>.Success(queue.Next().Single(item => item.RequestId == request.RequestId));
            },
            cancellationToken);

        static Result<QueueItem> Refuse(string code, string message, ErrorType type) =>
            Result<QueueItem>.Failure(new Error(code, message, type));
    }

    public Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        return WithQueueAsync(
            guest.Venue,
            queue => Remove(
                queue,
                item => item.RequestId == requestId && item.Comanda == guest.Comanda && item.DeviceId == guest.DeviceId,
                request => queue.Hidden.Add(request)),
            cancellationToken);
    }

    public Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        return WithQueueAsync<IReadOnlyList<FinishedItem>>(
            guest.Venue,
            queue =>
            [
                .. queue.Finished
                    .AsEnumerable()
                    .Reverse()
                    .Where(finished => finished.Item.Comanda == guest.Comanda)
                    .Take(limit)
                    .Select(finished => new FinishedItem(finished.Item.RequestId, finished.Item.Media, finished.Reason, finished.At)),
            ],
            cancellationToken);
    }

    public Task<IReadOnlyList<MediaItem>> ListByDeviceAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        return WithQueueAsync<IReadOnlyList<MediaItem>>(
            guest.Venue,
            queue =>
            [
                .. queue.Requested
                    .AsEnumerable()
                    .Reverse()
                    .Where(item => item.DeviceId == guest.DeviceId && item.RequestedAt >= time.GetUtcNow() - Retention)
                    .Select(item => item.Media)
                    .DistinctBy(media => media.MediaId)
                    .Take(limit),
            ],
            cancellationToken);
    }

    public Task<Result> VoteAsync(GuestIdentity guest, Guid requestId, int value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        return WithQueueAsync(
            guest.Venue,
            async (queue, modules) =>
            {
                if (value is < -1 or > 1)
                {
                    return Result.Failure(new Error("VOTE_VALUE_INVALID", "Voto inválido.", ErrorType.Validation));
                }

                if (modules.GetService<IComandaBlocks>() is { } blocks && await blocks.IsBlockedAsync(guest.Venue, guest.Comanda, cancellationToken))
                {
                    return Result.Failure(ComandaBlocked);
                }

                var request = queue.Waiting.Find(item => item.RequestId == requestId);
                if ((request ?? queue.FindPast(item => item.RequestId == requestId)) is not { } known)
                {
                    return Result.Failure(RequestNotFound);
                }

                if (known.Comanda == guest.Comanda)
                {
                    return Result.Failure(new Error("VOTE_OWN", "Não dá para votar na música da sua comanda.", ErrorType.Forbidden));
                }

                if (request is null)
                {
                    return Result.Failure(NotWaiting);
                }

                var before = queue.ScoreOf(request);
                queue.Votes[(requestId, guest.Comanda)] = value;
                var score = queue.ScoreOf(request);
                var limit = (await modules.GetRequiredService<IVenuesModule>().GetRulesAsync(guest.Venue, cancellationToken)).VotesToRemove;
                if (limit > 0 && score < before && score <= -limit)
                {
                    queue.Waiting.Remove(request);
                    queue.Finished.Add(new Finished(request, FinishReason.VotedOut, time.GetUtcNow()));
                }

                return Result.Success();
            },
            cancellationToken);
    }

    public Task<IReadOnlyDictionary<Guid, int>> ListVotesAsync(GuestIdentity guest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        return WithQueueAsync<IReadOnlyDictionary<Guid, int>>(
            guest.Venue,
            queue => queue.Waiting
                .Select(item => (item.RequestId, Value: queue.Votes.GetValueOrDefault((item.RequestId, guest.Comanda))))
                .Where(vote => vote.Value != 0)
                .ToDictionary(vote => vote.RequestId, vote => vote.Value),
            cancellationToken);
    }

    public Task<IReadOnlyList<VotesAgainst>> ListVotesAgainstAsync(VenueId venue, CancellationToken cancellationToken) =>
        WithQueueAsync<IReadOnlyList<VotesAgainst>>(
            venue,
            queue =>
            [
                .. queue.Waiting.Select(item => queue.AgainstOf(item, votedOut: false)).Where(item => item.Against.Count > 0),
                .. queue.Finished
                    .AsEnumerable()
                    .Reverse()
                    .Where(finished => finished.Reason == FinishReason.VotedOut)
                    .Take(MaxVotedOut)
                    .Select(finished => queue.AgainstOf(finished.Item, votedOut: true)),
            ],
            cancellationToken);

    public Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) =>
        WithQueueAsync(
            venue,
            queue => Remove(
                queue,
                item => item.RequestId == requestId,
                request => queue.Finished.Add(new Finished(request, FinishReason.Removed, time.GetUtcNow()))),
            cancellationToken);

    public Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken) =>
        WithQueueAsync(venue, queue => queue.PausedAt = accepting ? null : time.GetUtcNow(), cancellationToken);

    public Task ClearAsync(VenueId venue, CancellationToken cancellationToken) =>
        WithQueueAsync(
            venue,
            queue =>
            {
                queue.Finished.AddRange(queue.Waiting.Select(item => new Finished(item, FinishReason.Removed, time.GetUtcNow())));
                queue.Waiting.Clear();
                return true;
            },
            cancellationToken);

    public Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken) =>
        WithQueueAsync(
            venue,
            async (queue, modules) =>
            {
                if (queue.Now is not null)
                {
                    return queue.Now;
                }

                var request = queue.Waiting.FirstOrDefault();
                if (request is null || houseFirst)
                {
                    // A da casa que está há mais tempo sem começar; a que nunca começou (-1) vem primeiro.
                    var playlist = await modules.GetRequiredService<ICatalogModule>().GetHousePlaylistAsync(venue, cancellationToken);
                    var house = playlist.MinBy(media => queue.Started.LastIndexOf(media.MediaId));
                    request = house is null ? request : NewItem(house);
                }

                if (request is null)
                {
                    return null;
                }

                queue.Waiting.Remove(request);
                queue.Started.Add(request.Media.MediaId);
                queue.Now = request with { StartedAt = time.GetUtcNow(), Score = queue.ScoreOf(request) };
                return queue.Now;
            },
            cancellationToken);

    public Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken)
    {
        if (reason is FinishReason.Removed or FinishReason.VotedOut)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Removed e VotedOut são só para o pedido que ainda espera.");
        }

        return WithQueueAsync(
            venue,
            queue =>
            {
                if (queue.Now is null || queue.Now.RequestId != requestId)
                {
                    return false;
                }

                queue.Finished.Add(new Finished(queue.Now, reason, time.GetUtcNow()));
                queue.Now = null;
                return true;
            },
            cancellationToken);
    }

    /// <summary>O resumo preparado, ou tudo zero. Sem dizer a noite, vale a atual: abrir na que acabou é regra da SPEC-0039.</summary>
    public async Task<NightSummary> GetNightSummaryAsync(VenueId venue, DateOnly? night, CancellationToken cancellationToken)
    {
        var last = (await scopes.GetRulesAsync(venue, cancellationToken)).NightOf(time.GetUtcNow());
        var wanted = night ?? last;
        return _summaries.GetValueOrDefault((venue, wanted)) ?? new NightSummary
        {
            Night = wanted,
            FirstNight = last.AddDays(-29),
            LastNight = last,
            ComandasRequesting = 0,
            Requests = 0,
            Played = 0,
            Skipped = 0,
            RemovedByVenue = 0,
            Failed = 0,
            HouseSongs = 0,
            LongestSilence = TimeSpan.Zero,
            TotalSilence = TimeSpan.Zero,
            StalledTime = TimeSpan.Zero,
            TopSongs = [],
        };
    }

    /// <summary>Apaga os pedidos da comanda e os votos que ela deu; o número é só o dos pedidos. O bloqueio é do <see cref="FakeComandaBlocks"/>, onde ele já não vale depois da noite.</summary>
    public Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken) =>
        WithQueueAsync(
            venue,
            async (queue, modules) =>
            {
                var rules = await modules.GetRequiredService<IVenuesModule>().GetRulesAsync(venue, cancellationToken);
                queue.ForgetVotes(comanda, item => rules.NightOf(item.RequestedAt) == night);
                return queue.Forget(item => item.Comanda == comanda && rules.NightOf(item.RequestedAt) == night);
            },
            cancellationToken);

    public void Dispose() => _gate.Dispose();

    private static Result Remove(VenueQueue queue, Predicate<QueueItem> match, Action<QueueItem> remember)
    {
        var request = queue.Waiting.Find(match);
        if (request is null)
        {
            return Result.Failure(queue.FindPast(match) is null ? RequestNotFound : NotWaiting);
        }

        queue.Waiting.Remove(request);
        remember(request);
        return Result.Success();
    }

    private QueueItem NewItem(MediaItem media) => new()
    {
        RequestId = Guid.NewGuid(),
        Media = media,
        RequestedAt = time.GetUtcNow(),
        Position = 0,
        WaitAhead = TimeSpan.Zero,
    };

    private Task<T> WithQueueAsync<T>(VenueId venue, Func<VenueQueue, T> use, CancellationToken cancellationToken) =>
        WithQueueAsync(venue, (queue, _) => Task.FromResult(use(queue)), cancellationToken);

    private async Task<T> WithQueueAsync<T>(VenueId venue, Func<VenueQueue, IServiceProvider, Task<T>> use, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_queues.TryGetValue(venue, out var queue))
            {
                queue = new VenueQueue();
                _queues[venue] = queue;
            }

            // Um escopo por operação: o dublê é singleton e os outros módulos podem ser os de verdade, scoped.
            await using var scope = scopes.CreateAsyncScope();
            var rules = await scope.ServiceProvider.GetRequiredService<IVenuesModule>().GetRulesAsync(venue, cancellationToken);
            queue.HideOtherNights(rules, time.GetUtcNow());

            // Bloquear apaga os votos da comanda no que espera. O FakeComandaBlocks sempre lê a fila depois de bloquear.
            if (queue.Votes.Count > 0 && scope.ServiceProvider.GetService<IComandaBlocks>() is { } blocks)
            {
                foreach (var blocked in await blocks.ListAsync(venue, cancellationToken))
                {
                    queue.ForgetVotes(blocked, queue.Waiting.Contains);
                }
            }

            return await use(queue, scope.ServiceProvider);
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record Finished(QueueItem Item, FinishReason Reason, DateTimeOffset At);

    private sealed class VenueQueue
    {
        public QueueItem? Now { get; set; }

        // Por ordem de chegada; Position e WaitAhead só valem no que Next devolve.
        public List<QueueItem> Waiting { get; } = [];

        // Todos os pedidos de comanda, de qualquer noite e fim, na ordem em que chegaram.
        public List<QueueItem> Requested { get; } = [];

        // Os que acabaram nesta noite, do fim mais antigo para o mais novo.
        public List<Finished> Finished { get; } = [];

        // O que o próprio cliente tirou e o que é de outra noite: existem, mas não esperam nem aparecem em lista nenhuma.
        public List<QueueItem> Hidden { get; } = [];

        // As músicas que já começaram, da casa ou de comanda, na ordem.
        public List<Guid> Started { get; } = [];

        // O último voto de cada comanda em cada pedido; 0 é voto tirado.
        public Dictionary<(Guid Request, int Comanda), int> Votes { get; } = [];

        public DateTimeOffset? PausedAt { get; set; }

        public List<QueueItem> Next()
        {
            var ahead = TimeSpan.Zero;
            var next = new List<QueueItem>(Waiting.Count);
            foreach (var item in Waiting)
            {
                next.Add(item with { Position = next.Count + 1, WaitAhead = ahead, Score = ScoreOf(item) });
                ahead += item.Media.Duration;
            }

            return next;
        }

        public int ScoreOf(QueueItem item) => Votes.Where(vote => vote.Key.Request == item.RequestId).Sum(vote => vote.Value);

        public VotesAgainst AgainstOf(QueueItem item, bool votedOut) => new(
            item.RequestId,
            item.Media.Title,
            item.Comanda!.Value,
            votedOut,
            [.. Votes.Where(vote => vote.Key.Request == item.RequestId && vote.Value < 0).Select(vote => vote.Key.Comanda).Order()]);

        // O que já não espera: toca, acabou, foi tirado pelo dono ou é de outra noite.
        public QueueItem? FindPast(Predicate<QueueItem> match) =>
            Now is not null && match(Now) ? Now : Finished.Find(finished => match(finished.Item))?.Item ?? Hidden.Find(match);

        // Apaga os votos que esta comanda deu nestes pedidos.
        public void ForgetVotes(int comanda, Func<QueueItem, bool> match)
        {
            foreach (var request in Requested.Where(match))
            {
                Votes.Remove((request.RequestId, comanda));
            }
        }

        // Tira os pedidos de onde estiverem e devolve quantos eram.
        public int Forget(Predicate<QueueItem> match)
        {
            Now = Now is not null && match(Now) ? null : Now;
            Waiting.RemoveAll(match);
            Finished.RemoveAll(finished => match(finished.Item));
            Hidden.RemoveAll(match);
            return Requested.RemoveAll(match);
        }

        // A virada da noite: só a música que toca continua.
        public void HideOtherNights(VenueRules rules, DateTimeOffset now)
        {
            var night = rules.NightOf(now);
            Hidden.AddRange(Waiting.Where(item => rules.NightOf(item.RequestedAt) != night));
            Waiting.RemoveAll(item => rules.NightOf(item.RequestedAt) != night);
            Hidden.AddRange(Finished.Where(finished => rules.NightOf(finished.At) != night).Select(finished => finished.Item));
            Finished.RemoveAll(finished => rules.NightOf(finished.At) != night);
            if (PausedAt is { } pausedAt && rules.NightOf(pausedAt) != night)
            {
                PausedAt = null;
            }
        }
    }
}
