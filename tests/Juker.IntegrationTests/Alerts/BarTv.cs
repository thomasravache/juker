using AwesomeAssertions;
using Juker.IntegrationTests.Playback;

namespace Juker.IntegrationTests.Alerts;

/// <summary>A TV de um bar, que fala com o Juker só quando o teste manda. O ponto da música anda com o relógio do teste.</summary>
internal sealed class BarTv(TvClient tv, TimeProvider time) : IDisposable
{
    private Guid? _song;
    private DateTimeOffset _since;

    /// <summary>Bate como quem toca, na música que o Juker mandou.</summary>
    public async Task PlayAsync()
    {
        var song = await LoadAsync();
        await tv.PlayAsync(song, 1 + (time.GetUtcNow() - _since).TotalSeconds);
    }

    /// <summary>Bate com a música sempre no mesmo ponto.</summary>
    public async Task StayStillAsync() => await tv.PlayAsync(await LoadAsync(), 10);

    /// <summary>Bate com um problema que não deixa sair som.</summary>
    public async Task ReportAsync(string problem) => await tv.SyncAsync(new TvMessage(_song, "loading", Problem: problem));

    /// <summary>Bate sem ter carregado nada.</summary>
    public Task IdleAsync() => tv.IdleAsync();

    /// <summary>A música que toca falha antes dos 30 s, e a TV já fica com a próxima, se houver.</summary>
    public async Task FailAsync()
    {
        var reply = await tv.FailAsync(await LoadAsync(), "broken");
        (_song, _since) = (reply.Now?.RequestId, time.GetUtcNow());
    }

    /// <summary>A música que toca acaba.</summary>
    public async Task EndAsync()
    {
        var reply = await tv.EndAsync(await LoadAsync());
        (_song, _since) = (reply.Now?.RequestId, time.GetUtcNow());
    }

    /// <summary>A música que toca já saiu por estes segundos.</summary>
    public async Task PlayForAsync(double seconds) => await tv.PlayAsync(await LoadAsync(), seconds);

    public void Dispose() => tv.Dispose();

    private async Task<Guid?> LoadAsync()
    {
        var reply = await tv.IdleAsync();
        reply.Now.Should().NotBeNull("o bar tem o que tocar");
        if (reply.Now!.RequestId != _song)
        {
            (_song, _since) = (reply.Now.RequestId, time.GetUtcNow());
        }

        return _song;
    }
}
