namespace Juker.Web.UnitTests.Tv;

/// <summary>O que a tela mostra, com os campos da seção 6 da SPEC-0045, sempre todos.</summary>
internal sealed record TvView
{
    public required string Screen { get; init; }

    public required string? Notice { get; init; }

    public required int? RetryIn { get; init; }

    public required string? Venue { get; init; }

    public required Current? Song { get; init; }

    public required IReadOnlyList<TvAnswer.NextSong>? Next { get; init; }

    public required string? Invite { get; init; }

    public required string? Code { get; init; }

    public required string? Address { get; init; }

    public required string? QrUrl { get; init; }

    /// <summary>Os três que escolhem os blocos, nesta ordem: <c>song offline open</c>; o nulo é um traço.</summary>
    public string Choice => $"{Screen} {Notice ?? "-"} {Invite ?? "-"}";

    internal sealed record Current
    {
        public required string Title { get; init; }

        public required string Artist { get; init; }

        public required string? Kind { get; init; }

        public required int? Comanda { get; init; }
    }
}
