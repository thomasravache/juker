using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Playback;
using Juker.Web.UnitTests.Tv;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>
/// A página da TV contra o servidor de verdade: o <c>core.js</c> decide, o player é de mentira e cada <c>sync</c> é um POST. Anda
/// de meio em meio segundo, com o relógio do host junto, e a resposta chega no meio segundo seguinte.
/// </summary>
internal sealed class TvPage(PlaybackHost host, TvClient tv, TvCore core, IEnumerable<TvSong> songs)
{
    private const double Beat = 0.5;

    private readonly List<string> _moves = [];
    private readonly List<TvView> _views = [];
    private TvBody? _toSend;
    private string? _reply;

    public TvPlayer Player { get; } = new(videoId => songs.Single(song => string.Equals(song.VideoId, videoId, StringComparison.Ordinal)));

    /// <summary>Segundos desde que a página abriu.</summary>
    public double Now { get; private set; }

    /// <summary>O que a página fez, na ordem, sem as batidas e a tela.</summary>
    public IReadOnlyList<string> Moves => _moves;

    /// <summary>Cada <c>view</c> que saiu, na ordem.</summary>
    public IReadOnlyList<TvView> Views => _views;

    /// <summary>A última batida enviada.</summary>
    public TvBody? LastBody { get; private set; }

    /// <summary>A última resposta que a página recebeu.</summary>
    public TvReply? LastReply { get; private set; }

    /// <summary>Anda até isto valer, por no máximo estes segundos.</summary>
    public async Task PlayUntilAsync(string what, Func<bool> done, double seconds)
    {
        for (var end = Now + seconds; !done(); Now += Beat)
        {
            Now.Should().BeLessThan(end, "em {0} s tem de acontecer: {1}. Até aqui: {2}", seconds, what, string.Join(", ", _moves));
            await PlayBeatAsync();
            host.Advance(Beat);
        }
    }

    public Task PlayAsync(double seconds)
    {
        var end = Now + seconds;
        return PlayUntilAsync("o tempo passar", () => Now >= end, seconds + Beat);
    }

    private async Task PlayBeatAsync()
    {
        if (_reply is { } reply)
        {
            _reply = null;
            LastReply = JsonSerializer.Deserialize<TvReply>(reply, JsonSerializerOptions.Web);
            Do(core.Answer(Now, reply));
        }

        foreach (var report in Player.Advance(Now))
        {
            Do(report.Failure is null
                ? core.Player(Now, report.VideoId, report.Status!, report.Position)
                : core.Error(Now, report.VideoId, report.Failure));
        }

        Do(core.Tick(Now));
        if (_toSend is { } body)
        {
            (_toSend, LastBody) = (null, body);
            using var response = await tv.PostAsync(JsonSerializer.Serialize(body, JsonSerializerOptions.Web));
            _reply = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.OK, "a rota aceita {0}, e respondeu {1}", body, _reply);
        }
    }

    private void Do(IReadOnlyList<TvCommand> commands)
    {
        foreach (var command in commands)
        {
            switch (command.Do)
            {
                case "sync":
                    (_toSend is null && _reply is null).Should().BeTrue("a TV faz uma chamada por vez");
                    _toSend = command.Body;
                    continue;
                case "show":
                    _views.Add(command.View!);
                    continue;
                case "load":
                    Player.Load(command.VideoId!, command.StartAt!.Value, Now);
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
            }

            _moves.Add(command.ToString());
        }
    }
}
