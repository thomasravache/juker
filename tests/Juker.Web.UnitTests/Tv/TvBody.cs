using System.Globalization;

namespace Juker.Web.UnitTests.Tv;

/// <summary>O corpo de uma batida: os seis campos da SPEC-0020, sempre todos.</summary>
internal sealed record TvBody
{
    public required string? Playing { get; init; }

    public required string State { get; init; }

    public required double Position { get; init; }

    public required double Played { get; init; }

    public required string? Failure { get; init; }

    public required string? Problem { get; init; }

    public bool Is(string state) => string.Equals(State, state, StringComparison.Ordinal);

    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"{Playing ?? "nada"} {State} em {Position}, tocou {Played}{Suffix(Failure)}{Suffix(Problem)}");

    private static string Suffix(string? text) => text is null ? "" : $", {text}";
}
