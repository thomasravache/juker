using System.Globalization;
using AwesomeAssertions;

namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// A TV inteira de mentira: o <c>core.js</c> de verdade, o player, o servidor e o relógio. A cada meio segundo o core ouve o
/// player e depois um <c>tick</c>, como a página faz; a resposta de uma chamada chega na hora dela. As horas são
/// <c>minuto:segundo</c>, como na spec.
/// </summary>
internal sealed class TvStage
{
    private const int TenthsPerBeat = 5;
    private const double GiveUpAfter = 5;

    private readonly TvCore _core;
    private readonly List<(double At, TvCommand Command)> _moves = [];
    private readonly List<TvCall> _calls = [];
    private readonly HashSet<string> _loaded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _over = new(StringComparer.Ordinal);
    private TvAnswer.CurrentSong? _now;
    private string? _request;
    private TvCall? _inFlight;
    private bool _isLate;
    private int _tenths;
    private bool _gone;

    public TvStage(TvBar bar, TvCore? core = null)
    {
        Bar = bar;
        Player = new TvPlayer(bar.Find);
        _core = core ?? TvCore.Load();
    }

    public TvBar Bar { get; }

    public TvPlayer Player { get; }

    public double Now => _tenths / 10.0;

    /// <summary>Quanto dura a próxima chamada, até 4,9 s, e se o servidor só a atende no fim dela, e não no começo.</summary>
    public Func<(double Seconds, bool Late)> NextCall { get; set; } = () => (0.5, false);

    public IReadOnlyList<TvCall> Calls => _calls;

    /// <summary>O que a tela mostra agora.</summary>
    public TvView? View { get; private set; }

    /// <summary>Quantas vezes a tela mudou.</summary>
    public int Shows { get; private set; }

    /// <summary>O que a TV fez, com a hora, sem as batidas e a tela: <c>1:31 load video-A 0</c>.</summary>
    public IEnumerable<string> Moves => _moves.Select(move => $"{Clock(move.At)} {move.Command}");

    /// <summary>A última vez em que a posição andou ou outra música foi carregada. O mesmo vídeo em outro pedido é outra música.</summary>
    public double LastProgress { get; private set; }

    /// <summary>Anda até esta hora, sem entrar nela: o que o teste muda agora já vale nela.</summary>
    public void PlayUntil(string clock)
    {
        var parts = clock.Split(':');
        PlayUntil((int.Parse(parts[0], CultureInfo.InvariantCulture) * 60) + double.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    public void PlayUntil(double seconds)
    {
        for (var end = (int)Math.Round(seconds * 10); _tenths < end; _tenths++)
        {
            PlayInstant();
        }
    }

    /// <summary>O player conta um problema, ou que ele acabou.</summary>
    public void Report(string? problem) => Do(_core.Problem(Now, problem));

    /// <summary>Uma hora como a spec escreve: <c>1:31</c>, <c>0:20.5</c>.</summary>
    public static string Clock(double seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)(seconds / 60)}:{seconds % 60:00.#}");

    private void PlayInstant()
    {
        Receive();
        if (_tenths % TenthsPerBeat == 0)
        {
            var reports = Player.Advance(Now);
            if (Player.Ended && _request is not null)
            {
                _over.Add(_request);
            }

            foreach (var report in reports)
            {
                Do(report.Failure is null
                    ? _core.Player(Now, report.VideoId, report.Status!, report.Position)
                    : _core.Error(Now, report.VideoId, report.Failure));
            }

            Do(_core.Tick(Now));
            Receive();
        }

        LastProgress = Math.Max(LastProgress, Player.AdvancedAt);
    }

    // Entrega o que chega agora. Chamada que não demora pode puxar outra no mesmo instante, mas não sem parar.
    private void Receive()
    {
        for (var turns = 0; _inFlight is { } call && call.EndedAt <= Now; turns++)
        {
            turns.Should().BeLessThan(10, "a TV não pode chamar sem parar às {0}", Clock(Now));
            if (_isLate)
            {
                call = call with { Answer = Bar.Sync(call.Body, Now) };
                _calls[^1] = call;
            }

            _inFlight = null;
            _now = call.Answer is null ? _now : call.Answer.Now;
            Do(call.Answer is null ? _core.Silence(Now) : _core.Answer(Now, call.Answer));
        }
    }

    private void Do(IReadOnlyList<TvCommand> commands)
    {
        if (_gone)
        {
            commands.Should().BeEmpty("nada sai depois de recarregar a página");
        }

        foreach (var command in commands)
        {
            Do(command);
        }
    }

    private void Do(TvCommand command)
    {
        switch (command.Do)
        {
            case "sync":
                Call(command.Body!);
                return;
            case "show":
                View = command.View;
                Shows++;
                return;
            case "load":
                Load(command.VideoId!, command.StartAt!.Value);
                break;
            case "play":
                Player.Play();
                break;
            case "pause":
                Player.Pause();
                break;
            case "stop":
                Player.Stop();
                break;
            case "reloadPage":
                _gone = true;
                break;
        }

        _moves.Add((Now, command));
    }

    // O vídeo da última resposta é do pedido dela; outro é da reserva, que não tem pedido.
    private void Load(string videoId, double startAt)
    {
        var request = string.Equals(videoId, _now?.ExternalId, StringComparison.Ordinal) ? _now!.RequestId : null;
        var isReload = string.Equals(request, _request, StringComparison.Ordinal)
            && string.Equals(videoId, Player.VideoId, StringComparison.Ordinal);
        LastProgress = isReload ? LastProgress : Now;
        _request = request;
        if (request is not null)
        {
            _loaded.Add(request);
            _over.Remove(request);
        }

        Player.Load(videoId, startAt, Now);
    }

    private void Call(TvBody body)
    {
        _inFlight.Should().BeNull("às {0} a chamada anterior ainda não acabou", Clock(Now));
        var (seconds, late) = NextCall();
        _isLate = late && !Bar.Down;
        var answer = _isLate ? null : Bar.Sync(body, Now);
        var end = answer is null && !_isLate ? Now + GiveUpAfter : Now + seconds;
        _inFlight = new TvCall(body, Now, Math.Round(end, 1), answer, FalseWarning(body));
        _calls.Add(_inFlight);
    }

    // A verdade está no player: o vídeo deste pedido foi carregado e acabou de tocar, ou tem mesmo um defeito.
    private string? FalseWarning(TvBody body)
    {
        if (body.State is not ("ended" or "failed"))
        {
            return null;
        }

        if (body.Playing is null || Bar.VideoOf(body.Playing) is not { } video || !_loaded.Contains(body.Playing))
        {
            return $"{body} é de uma música que não carregou";
        }

        return body.State switch
        {
            "ended" when !_over.Contains(body.Playing) => $"{body}, mas o vídeo não acabou",
            "failed" when !Bar.Find(video).CanFail => $"{body}, mas o vídeo não tem defeito",
            _ => null,
        };
    }
}
