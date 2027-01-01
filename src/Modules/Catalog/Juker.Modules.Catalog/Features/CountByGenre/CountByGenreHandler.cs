using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.CountByGenre;

internal sealed class CountByGenreHandler(CatalogDbContext db) : IQueryHandler<CountByGenreQuery, GenreCounts>
{
    public async Task<Result<GenreCounts>> Handle(CountByGenreQuery query, CancellationToken ct)
    {
        // Uma linha por combinação de gêneros, e não uma por música. A combinação conta em cada gênero dela.
        var groups = await db.CatalogSongs
            .Where(song => song.Item.Playable)
            .GroupBy(song => song.Genres)
            .Select(songs => new { Genres = songs.Key, Songs = songs.Count() })
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var byGenre = GenreList.All.ToDictionary(
            genre => genre.Genre, genre => groups.Where(group => group.Genres.HasFlag(genre.Genre)).Sum(group => group.Songs));
        var withoutGenre = groups.Where(group => group.Genres == Genres.None).Sum(group => group.Songs);
        return Result<GenreCounts>.Success(new GenreCounts(byGenre, withoutGenre));
    }
}
