namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// O player de mentira. Anda de meio em meio segundo e, em cada um, diz o estado e a posição do vídeo, com os defeitos que a
/// <see cref="TvSong"/> pede. O vídeo carregado começa a tocar no meio segundo seguinte.
/// </summary>
internal sealed class TvPlayer(Func<string, TvSong> find)
{
    private const double Beat = 0.5;

    private TvSong? _song;
    private string? _previous;
    private double _previousPosition;
    private double _loadedAt;
    private double _ad;
    private int _loads;
    private int _repeats;
    private bool _started;
    private bool _paused;
    private bool _errorGiven;

    public double Position { get; private set; }

    /// <summary>O último carregado, mesmo depois de parar.</summary>
    public string? VideoId => _song?.VideoId;

    /// <summary>Se o vídeo carregado tocou até o fim.</summary>
    public bool Ended { get; private set; }

    /// <summary>Quando a posição andou pela última vez, de verdade.</summary>
    public double AdvancedAt { get; private set; }

    /// <summary>O navegador não deixa tocar: o vídeo carrega e fica pausado.</summary>
    public bool Blocked { get; set; }

    public void Load(string videoId, double startAt, double at)
    {
        var isReload = string.Equals(videoId, VideoId, StringComparison.Ordinal);
        _loads = isReload ? _loads + 1 : 1;
        (_previous, _previousPosition) = isReload ? (_previous, _previousPosition) : (VideoId, Position);
        _song = find(videoId);
        _loadedAt = at;
        _ad = _song.AdSeconds;
        _repeats = _song.RepeatsEnd ? 2 : 0;
        (Position, _started, _paused, _errorGiven, Ended) = (startAt, false, false, false, false);
    }

    public void Play() => _paused = false;

    /// <summary>Pausa, pelo Juker ou pelo controle remoto. Só o que já toca.</summary>
    public void Pause() => _paused = _started && !Ended;

    public void Stop() => Pause();

    /// <summary>O que o player diz neste meio segundo.</summary>
    public IReadOnlyList<TvReport> Advance(double at)
    {
        if (_song is null)
        {
            return [];
        }

        if (_repeats > 0)
        {
            _repeats--;
            return [.. Stale(), Status("ended")];
        }

        if (at <= _loadedAt)
        {
            return [Status("unstarted", 0)];
        }

        if (_song.Error is { } failure && _loads <= _song.ErrorLoads)
        {
            var first = !_errorGiven;
            _errorGiven = true;
            return first ? [new TvReport(_song.VideoId, Status: null, Failure: failure)] : [Status("unstarted", 0)];
        }

        return _started ? [Continue(at)] : [Start(at), .. Stale()];
    }

    // O fim do vídeo anterior, com o endereço dele.
    private IEnumerable<TvReport> Stale() =>
        _song!.RepeatsEnd && _previous is not null ? [new TvReport(_previous, "ended", _previousPosition)] : [];

    private TvReport Start(double at)
    {
        if (Blocked)
        {
            return Status("paused");
        }

        if (_song!.NeverStarts || _ad > 0)
        {
            _ad -= Beat;
            return Status("unstarted", 0);
        }

        // A primeira carga dá a posição velha uma vez; a de verdade vem em seguida.
        _started = true;
        return _song.RepeatsPosition && _loads == 1 ? Status("playing", _previousPosition) : Status("playing");
    }

    private TvReport Continue(double at)
    {
        if (_paused)
        {
            return Status("paused");
        }

        var stalled = !Ended && _song!.StallsAt <= Position && _loads <= _song.StallLoads;
        if (!Ended && !stalled)
        {
            Position += Beat;
            AdvancedAt = at;
            Ended = Position >= _song!.Seconds;
        }

        return Status(Ended ? "ended" : "playing");
    }

    private TvReport Status(string status, double? position = null) => new(VideoId!, status, position ?? Position);
}
