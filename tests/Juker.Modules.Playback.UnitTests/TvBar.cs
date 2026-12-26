using System.Globalization;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>
/// Um bar em memória: faz o que a regra manda, na ordem da <see cref="PlayerDecision"/>, e guarda o histórico. A fila é por
/// ordem de chegada e a da casa, em rodízio. Horas são de São Paulo; o dia 4 de janeiro de 2030 é uma sexta-feira.
/// </summary>
internal sealed class TvBar
{
    private readonly Dictionary<string, MediaItem> _songs = new(StringComparer.Ordinal);
    private readonly List<QueueItem> _waiting = [];
    private readonly List<MediaItem> _house = [];
    private readonly List<BarStart> _starts = [];
    private readonly List<BarFinish> _finished = [];
    private readonly List<MediaItem> _offCatalog = [];
    private int _requests;

    /// <summary>Um bar às 20:00:00 de sexta-feira, sem nada tocando.</summary>
    public TvBar() => MoveTo("20:00:00");

    public static VenueRules Rules { get; } = new() { ComandaMin = 1, ComandaMax = 300 };

    public DateTimeOffset Clock { get; private set; }

    public PlayerState State { get; private set; } = new();

    public QueueItem? Now { get; private set; }

    public IReadOnlyList<BarStart> Starts => _starts;

    public IReadOnlyList<BarFinish> Finished => _finished;

    /// <summary>Os vídeos que saíram do catálogo, na ordem e com repetição.</summary>
    public IReadOnlyList<MediaItem> OffCatalog => _offCatalog;

    /// <summary>Se a fila tem o que começar agora.</summary>
    public bool HasNext => _waiting.Count > 0 || _house.Count > 0;

    /// <summary>Se o último fim avisado foi ignorado por ser cedo demais.</summary>
    public bool EndIgnored { get; private set; }

    /// <summary>Um bar em que a primeira destas músicas começou às 20:00:00 e as outras esperam.</summary>
    public static TvBar Playing(params string[] titles)
    {
        var bar = new TvBar();
        bar.Request(titles);
        bar.Idle();
        return bar;
    }

    public void MoveTo(string hour, int day = 4) => Clock = new DateTimeOffset(
        new DateOnly(2030, 1, day), TimeOnly.Parse(hour, CultureInfo.InvariantCulture), TimeSpan.FromHours(-3)).ToUniversalTime();

    public void Advance(double seconds) => Clock = Clock.AddSeconds(seconds);

    /// <summary>Pedidos de comanda. O mesmo título é o mesmo vídeo em outro pedido.</summary>
    public void Request(params string[] titles) =>
        _waiting.AddRange(titles.Select(title => NewItem(SongOf(title)) with { Comanda = 12 }));

    public void SetHouse(params string[] titles)
    {
        _house.Clear();
        _house.AddRange(titles.Select(SongOf));
    }

    public void SetPaused(bool paused) => State = PlayerRule.SetPaused(State, paused, Rules, Clock);

    /// <summary>A TV que acabou de abrir: ainda não carregou nada.</summary>
    public BarAnswer Idle() => Send(new Beat());

    /// <summary>A TV fala da música atual.</summary>
    public BarAnswer Beat(
        BeatState state, double position = 0, double played = 0, BeatFailure? failure = null, BeatProblem? problem = null) => Send(new Beat
        {
            Playing = Now?.RequestId,
            State = state,
            Position = TimeSpan.FromSeconds(position),
            Played = TimeSpan.FromSeconds(played),
            Failure = failure,
            Problem = problem,
        });

    /// <summary>A TV toca a música atual, que está neste segundo desde que carregou.</summary>
    public BarAnswer Play(double seconds) => Beat(BeatState.Playing, seconds, seconds);

    public BarAnswer Fail(BeatFailure failure, double played = 0) => Beat(BeatState.Failed, played, played, failure);


    public BarAnswer Send(Beat beat)
    {
        var decision = PlayerRule.Decide(beat, Now, State, Rules, Clock);
        if (decision.Finish is { } reason)
        {
            _finished.Add(new BarFinish(Now ?? throw new InvalidOperationException("Não há música tocando para encerrar."), reason));
            Now = null;
        }

        foreach (var song in decision.Unplayable.Select(id => _songs.Values.Single(song => song.MediaId == id)))
        {
            _offCatalog.Add(song);
            _house.Remove(song);
        }

        if (decision.StartNext)
        {
            Start(decision.HouseFirst);
        }

        EndIgnored = decision.EndIgnored;
        State = decision.State;
        return new BarAnswer(
            Now?.Media.Title,
            Now?.RequestId,
            Now is null ? 0 : PlayerView.StartAt(State, Now).TotalSeconds,
            PlayerView.RetryIn(State, Now, Clock));
    }

    public PlayerStatus Status(bool connected = true) => PlayerView.StatusOf(State, connected, Now, Rules, Clock);

    // Como a fila de verdade: se algo já toca, nada muda.
    private void Start(bool houseFirst)
    {
        if (Now is not null || !HasNext)
        {
            return;
        }

        QueueItem next;
        if (_house.Count > 0 && (houseFirst || _waiting.Count == 0))
        {
            var song = _house[0];
            _house.RemoveAt(0);
            _house.Add(song);
            next = NewItem(song);
        }
        else
        {
            next = _waiting[0];
            _waiting.RemoveAt(0);
        }

        Now = next with { StartedAt = Clock };
        _starts.Add(new BarStart(Now, houseFirst));
    }

    // Em sequência, e não sorteados: a mesma noite gerada dá sempre os mesmos números.
    private QueueItem NewItem(MediaItem song) => new()
    {
        RequestId = new Guid(++_requests, 0, 1, new byte[8]),
        Media = song,
        RequestedAt = Clock,
        Position = 0,
        WaitAhead = TimeSpan.Zero,
    };

    private MediaItem SongOf(string title)
    {
        if (!_songs.TryGetValue(title, out var song))
        {
            song = new MediaItem
            {
                MediaId = new Guid(_songs.Count + 1, 0, 2, new byte[8]),
                Provider = "youtube",
                ExternalId = $"video-{title}",
                Title = title,
                Artist = "Artista de Teste",
                Kind = MediaKind.Clip,
                Duration = TimeSpan.FromMinutes(3),
                Playable = true,
            };
            _songs[title] = song;
        }

        return song;
    }
}
