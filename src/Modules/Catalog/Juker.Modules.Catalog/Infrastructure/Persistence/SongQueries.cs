using Juker.Modules.Catalog.Domain;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Infrastructure.Persistence;

internal static class SongQueries
{
    /// <summary>
    /// As que têm algum destes gêneros, ou todas se não há nenhum. Só poupa a leitura do que o bar não toca: quem decide o que o
    /// cliente pode pedir é a <see cref="RequestRule"/>.
    /// </summary>
    public static IQueryable<KnownSong> OfGenres(this IQueryable<KnownSong> songs, Genres genres) =>
        genres == Genres.None ? songs : songs.Where(song => (song.Genres & genres) != Genres.None);
}
