using System.Text.Json;
using Juker.Modules.Playback.Domain;

namespace Juker.Modules.Playback.Features.Sync;

/// <summary>
/// O corpo de uma batida (SPEC-0020, seção 6). Os textos são conferidos aqui, e não pelo conversor de enum do JSON, que
/// aceita vários valores separados por vírgula.
/// </summary>
internal sealed record SyncRequest
{
    private const double MaxSeconds = 86_400;

    private static readonly Dictionary<string, BeatState> States = NamesOf<BeatState>();
    private static readonly Dictionary<string, BeatFailure> Failures = NamesOf<BeatFailure>();
    private static readonly Dictionary<string, BeatProblem> Problems = NamesOf<BeatProblem>();

    public required Guid? Playing { get; init; }

    public required string? State { get; init; }

    public required double Position { get; init; }

    public required double Played { get; init; }

    public required string? Failure { get; init; }

    public required string? Problem { get; init; }

    /// <summary>A batida, ou nulo se algum texto está fora da lista ou algum número fora da faixa.</summary>
    public Beat? ToBeat()
    {
        if (!TryRead(State, States, out var state)
            || state is null
            || !TryRead(Failure, Failures, out var failure)
            || !TryRead(Problem, Problems, out var problem)
            || !IsInRange(Position)
            || !IsInRange(Played))
        {
            return null;
        }

        return new Beat
        {
            Playing = Playing,
            State = state.Value,

            // Em microssegundos, como o Postgres guarda: sem isso, a música parada pareceria avançar a cada batida.
            Position = TimeSpan.FromMicroseconds(Math.Round(Position * 1_000_000)),
            Played = TimeSpan.FromSeconds(Played),
            Failure = failure,
            Problem = problem,
        };
    }

    private static bool IsInRange(double seconds) => seconds is >= 0 and <= MaxSeconds;

    private static bool TryRead<T>(string? text, Dictionary<string, T> names, out T? value)
        where T : struct, Enum
    {
        value = text is not null && names.TryGetValue(text, out var found) ? found : null;
        return text is null || value is not null;
    }

    private static Dictionary<string, T> NamesOf<T>()
        where T : struct, Enum =>
        Enum.GetValues<T>().ToDictionary(value => JsonNamingPolicy.CamelCase.ConvertName(value.ToString()), StringComparer.Ordinal);
}
