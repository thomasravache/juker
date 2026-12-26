using System.Text.Json;
using Jint;
using Jint.Native;

namespace Juker.Web.UnitTests.Tv;

/// <summary>Um <c>TvCore</c> do <c>core.js</c>: cada chamada é um evento da seção 6 da SPEC-0045 e devolve os comandos, na ordem.</summary>
internal sealed class TvCore
{
    private readonly Engine _engine;
    private readonly JsValue _core;
    private readonly JsValue _step;

    private TvCore(Engine engine)
    {
        _engine = engine;
        _core = engine.Evaluate("new script.TvCore()");
        _step = engine.Evaluate("(core, event) => JSON.stringify(core.step(JSON.parse(event)))");
    }

    public static TvCore Load() => new(TvScripts.Import("tv/core.js"));

    /// <summary>Outro, que não sabe nada do primeiro: é a página recarregada.</summary>
    public TvCore Renew() => new(_engine);

    public IReadOnlyList<TvCommand> Tick(double at) => Step(new { type = "tick", at });

    public IReadOnlyList<TvCommand> Player(double at, string videoId, string status, double position) =>
        Step(new { type = "player", at, videoId, status, position });

    /// <summary>Uma posição que o JSON não leva, escrita em JavaScript: <c>NaN</c>, <c>undefined</c>, <c>'41'</c>.</summary>
    public IReadOnlyList<TvCommand> PlayerWithRawPosition(double at, string videoId, string status, string position) =>
        TvCommand.Read(_engine.Invoke(
            _engine.Evaluate("(core, event, position) => JSON.stringify(core.step({ ...JSON.parse(event), position }))"),
            _core,
            JsonSerializer.Serialize(new { type = "player", at, videoId, status }),
            _engine.Evaluate(position)).AsString());

    public IReadOnlyList<TvCommand> Error(double at, string videoId, string failure) => Step(new { type = "error", at, videoId, failure });

    public IReadOnlyList<TvCommand> Answer(double at, TvAnswer answer) => Answer(at, JsonSerializer.Serialize(answer, JsonSerializerOptions.Web));

    /// <summary>Uma resposta como chegou da rota.</summary>
    public IReadOnlyList<TvCommand> Answer(double at, string json)
    {
        using var body = JsonDocument.Parse(json);
        return Step(new { type = "answer", at, body = body.RootElement });
    }

    public IReadOnlyList<TvCommand> Silence(double at) => Step(new { type = "silence", at });

    public IReadOnlyList<TvCommand> Problem(double at, string? problem) => Step(new { type = "problem", at, problem });

    private IReadOnlyList<TvCommand> Step(object @event) =>
        TvCommand.Read(_engine.Invoke(_step, _core, JsonSerializer.Serialize(@event)).AsString());
}
