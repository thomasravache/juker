using Juker.Infrastructure;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.ImportSongs;

internal sealed class ImportSongsHandler(CatalogDbContext db, IIdGenerator ids, TimeProvider time)
    : ICommandHandler<ImportSongsCommand, ImportedSongs>
{
    public async Task<Result<ImportedSongs>> Handle(ImportSongsCommand command, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);

            var codes = command.Songs.Select(song => song.VideoId).ToList();
            var catalog = await db.Media
                .Where(media => codes.Contains(media.ExternalId))
                .ToDictionaryAsync(media => media.ExternalId, StringComparer.Ordinal, ct)
                .ConfigureAwait(false);
            var updated = catalog.Count;

            var now = time.GetUtcNow();
            foreach (var song in command.Songs)
            {
                if (!catalog.TryGetValue(song.VideoId, out var media))
                {
                    media = new Media(ids.NewId(), song.VideoId);
                    catalog.Add(song.VideoId, media);
                    db.Media.Add(media);
                }

                media.Import(song.Title, song.Artist, song.Kind, song.Duration, command.HasGenres ? song.Genres : null, now);
            }

            int? housePlaylist = null;
            if (command.Venue is { } venue)
            {
                var house = command.Songs.Where(song => song.House).Select(song => catalog[song.VideoId].Id).ToList();
                housePlaylist = await ReplaceHousePlaylistAsync(venue, house, ct).ConfigureAwait(false);
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);

            int? withoutGenre = command.HasGenres ? command.Songs.Count(song => song.Genres is Genres.None) : null;
            return Result<ImportedSongs>.Success(
                new ImportedSongs(command.Songs.Count - updated, updated, housePlaylist, withoutGenre));
        }
    }

    // Sem música da casa no arquivo, a playlist fica como está. Devolve o tamanho dela depois da importação.
    private async Task<int> ReplaceHousePlaylistAsync(VenueId venue, List<Guid> house, CancellationToken ct)
    {
        if (house.Count == 0)
        {
            return await db.HousePlaylist.CountAsync(ct).ConfigureAwait(false);
        }

        await db.HousePlaylist.ExecuteDeleteAsync(ct).ConfigureAwait(false);
        db.HousePlaylist.AddRange(house.Select((mediaId, position) => new HousePlaylistEntry(venue, mediaId, position)));
        return house.Count;
    }
}
