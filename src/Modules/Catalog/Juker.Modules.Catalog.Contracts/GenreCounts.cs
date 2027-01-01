using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Contracts;

/// <summary>Quantas músicas importadas tocam num bar, por gênero.</summary>
/// <param name="Songs">Os 14 gêneros de <see cref="GenreList.All"/>, também com 0.</param>
/// <param name="WithoutGenre">As que estão sem gênero.</param>
public sealed record GenreCounts(IReadOnlyDictionary<Genres, int> Songs, int WithoutGenre);
