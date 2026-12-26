namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// O servidor de mentira: a fila por ordem de chegada, a playlist da casa em rodízio e as regras da batida da SPEC-0020, com o
/// freio. Os IT-01 e IT-02 rodam contra o de verdade.
/// </summary>
internal sealed class TvBar(params TvSong[] requests)
{
    private readonly Queue<TvSong> _waiting = new(requests);
    private readonly Dictionary<string, TvSong> _videos =
        requests.DistinctBy(song => song.VideoId, StringComparer.Ordinal).ToDictionary(song => song.VideoId, StringComparer.Ordinal);
    private readonly Dictionary<string, string> _started = new(StringComparer.Ordinal);
    private TvSong[] _house = [];
    private int _houseStarts;
    private TvAnswer.CurrentSong? _now;
    private double _startedAt;
    private double _position;
    private double? _seenAt;
    private string? _problem;
    private int _failures;
    private double? _retryAt;

    /// <summary>O Juker está fora: nenhuma chamada tem resposta.</summary>
    public bool Down { get; set; }

    public bool Paused { get; set; }

    public string Version { get; set; } = "3b1f0c77a2d94e10";

    /// <summary>O pedido que toca agora, segundo o servidor.</summary>
    public string? NowPlaying => _now?.RequestId;

    /// <summary>Quantas vezes o freio mandou esperar.</summary>
    public int Brakes { get; private set; }

    /// <summary>Os pedidos encerrados, na ordem, com <c>played</c> ou <c>failed</c>.</summary>
    public List<string> Finished { get; } = [];

    public TvBar WithHouse(params TvSong[] songs)
    {
        _house = [.. songs.Select(song => song with { Comanda = null })];
        foreach (var song in _house)
        {
            _videos[song.VideoId] = song;
        }

        return this;
    }

    /// <summary>A primeira música já começou, e este é o ponto guardado dela.</summary>
    public TvBar StartedAt(double position)
    {
        Start(at: 0);
        _position = position;
        return this;
    }

    public TvSong Find(string videoId) => _videos[videoId];

    /// <summary>O vídeo de um pedido que já começou.</summary>
    public string? VideoOf(string requestId) => _started.GetValueOrDefault(requestId);

    /// <summary>O gerente pula a atual, com a TV no ar.</summary>
    public void Skip(double at)
    {
        (_now, Paused) = (null, false);
        Start(at);
    }

    /// <summary>Uma batida; nulo é sem resposta.</summary>
    public TvAnswer? Sync(TvBody body, double at)
    {
        if (Down)
        {
            return null;
        }

        (_seenAt, _problem) = (at, body.Problem);
        if (_now is not null && string.Equals(body.Playing, _now.RequestId, StringComparison.Ordinal))
        {
            Hear(body, at);
        }

        Start(at);
        return new TvAnswer
        {
            Now = _now is null ? null : _now with { StartAt = _position < 5 ? 0 : _position },
            Next = [.. _waiting.Take(3).Select(song => new TvAnswer.NextSong(song.Title, song.Artist, song.Comanda))],
            Paused = Paused,
            RetryIn = _now is null && _retryAt > at ? (int)Math.Ceiling(_retryAt.Value - at) : null,
            Reserve = [.. _house.Take(10).Select(song => new TvAnswer.ReserveSong("youtube", song.VideoId, song.Title, song.Artist))],
            Version = Version,
        };
    }

    // O que a TV conta da música atual.
    private void Hear(TvBody body, double at)
    {
        switch (body.State)
        {
            case "playing" or "paused":
                _position = body.Position;
                if (body is { State: "playing", Played: >= 5 })
                {
                    (_failures, _retryAt) = (0, null);
                }

                break;
            case "ended" when at - _startedAt >= 5:
            case "failed" when body.Played >= 30:
                Finish("played");
                break;
            case "failed":
                Finish("failed");
                if (++_failures >= 3)
                {
                    _retryAt = at + 30;
                    Brakes++;
                }

                break;
        }
    }

    private void Finish(string reason)
    {
        Finished.Add($"{_now!.RequestId} {reason}");
        _now = null;
    }

    // Começa a próxima, se nada toca e nada impede. Com o freio ligado, a da casa vem antes dos pedidos.
    private void Start(double at)
    {
        if (_now is not null || _problem is not null || _retryAt > at || at - _seenAt > 15)
        {
            return;
        }

        if (_house.Length > 0 && (_failures >= 3 || _waiting.Count == 0))
        {
            var song = _house[_houseStarts % _house.Length];
            _houseStarts++;
            _now = TvAnswer.CurrentSong.Of(song, $"casa-{_houseStarts}", startAt: 0);
        }
        else if (_waiting.TryDequeue(out var song))
        {
            _now = TvAnswer.CurrentSong.Of(song, song.RequestId, startAt: 0);
        }

        if (_now is not null)
        {
            _started[_now.RequestId] = _now.ExternalId;
        }

        (_startedAt, _position) = (at, 0);
    }
}
