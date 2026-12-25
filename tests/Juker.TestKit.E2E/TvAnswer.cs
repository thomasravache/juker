namespace Juker.TestKit.E2E;

/// <summary>O que o Juker responde a uma batida, com os nomes da seção 6 da SPEC-0020.</summary>
public sealed record TvAnswer
{
    public required string Venue { get; init; }

    /// <summary>A música atual, ou nula.</summary>
    public required TvSong? Now { get; init; }

    /// <summary>Até 3 da ordem justa.</summary>
    public required IReadOnlyList<TvNextSong> Next { get; init; }

    public required bool Paused { get; init; }

    public required bool Accepting { get; init; }

    /// <summary>Segundos até a próxima tentativa, só com o freio esperando.</summary>
    public required int? RetryIn { get; init; }

    public required string Code { get; init; }

    public required string Address { get; init; }

    public required string QrUrl { get; init; }

    /// <summary>As 10 primeiras da playlist da casa.</summary>
    public required IReadOnlyList<TvReserveSong> Reserve { get; init; }

    public required string Version { get; init; }
}
