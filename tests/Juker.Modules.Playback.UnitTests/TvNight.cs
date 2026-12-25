using CsCheck;
using Juker.Modules.Playback.Domain;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>
/// Uma noite gerada: até 200 batidas e pedidos de poucos vídeos, para o mesmo voltar muitas vezes. Na noite calma a TV bate a
/// cada 2 s e não tem problema, que é a condição do INV-03.
/// </summary>
internal sealed record TvNight(bool Calm, string[] House, string[] Requests, TvStep[] Steps)
{
    private const int MaxSteps = 200;

    private static readonly string[] Videos = ["V1", "V2", "V3", "V4", "V5"];

    // As bordas da tabela aparecem tanto quanto o resto.
    private static readonly Gen<double> Played = Gen.Frequency(
        (1, Gen.OneOf(0, 4.9, 5, 29.9, 30, 40)),
        (1, Gen.Int[0, 400].Select(tenths => tenths / 10.0)));

    private static readonly Gen<BeatProblem?> SomeProblem = Gen.Frequency<BeatProblem?>(
        (8, Gen.Const((BeatProblem?)null)),
        (1, Gen.Const((BeatProblem?)BeatProblem.SoundBlocked)),
        (1, Gen.Const((BeatProblem?)BeatProblem.PlayerNotReady)));

    /// <summary>Dois terços das noites são calmas; em metade delas quase tudo falha.</summary>
    public static Gen<TvNight> Any { get; } =
        from calm in Gen.Frequency((2, Gen.Const(true)), (1, Gen.Const(false)))
        from failing in Gen.Bool
        from house in Gen.Int[1, Videos.Length]
        from requests in Gen.OneOf(Videos).Array[0, 80]
        from steps in Gen.OneOf(StepOf(calm, failing).Array[0, MaxSteps], StepOf(calm, failing).Array[MaxSteps])
        select new TvNight(calm, Videos[..house], requests, steps);

    public TvBar NewBar()
    {
        var bar = new TvBar();
        bar.SetHouse(House);
        bar.Request(Requests);
        return bar;
    }

    public override string ToString() =>
        $"{(Calm ? "calma" : "com problemas")}, da casa {string.Join(' ', House)}, pedidos {string.Join(' ', Requests)}: {string.Join("; ", Steps.Select(step => step.ToString()))}";

    private static Gen<TvStep> StepOf(bool calm, bool failing) =>
        from seconds in calm ? Gen.Const(2) : Gen.Frequency((4, Gen.Const(2)), (1, Gen.Const(0)), (1, Gen.Int[1, 40]))
        from action in Gen.Frequency(
            (1, Gen.Const(TvAction.Reload)),
            (1, Gen.Const(TvAction.Stranger)),
            (1, Gen.Const(TvAction.Loading)),
            (failing ? 2 : 6, Gen.Const(TvAction.Playing)),
            (1, Gen.Const(TvAction.Paused)),
            (2, Gen.Const(TvAction.Ended)),
            (failing ? 12 : 3, Gen.Const(TvAction.Failed)),
            (3, Gen.Const(TvAction.Repeat)))
        from played in Played
        from failure in Gen.Frequency(
            (2, Gen.Const(BeatFailure.Unavailable)), (1, Gen.Const(BeatFailure.Broken)), (1, Gen.Const(BeatFailure.Stalled)))
        from problem in calm ? Gen.Const((BeatProblem?)null) : SomeProblem
        select new TvStep(seconds, action, played, failure, problem);
}
