using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>O que a comanda vê das buscas dela.</summary>
internal sealed class ExternalResultsReader(CatalogDbContext db, TimeProvider time)
{
    /// <summary>Bem mais que os 5 s da chamada: a vaga que passou disso é de um processo que caiu no meio, e volta para a comanda.</summary>
    public static readonly TimeSpan OnAirLimit = TimeSpan.FromMinutes(1);

    /// <summary>As buscas que contam no limite da comanda nesta noite: as respondidas e as que estão no ar.</summary>
    public Task<int> CountUsedAsync(GuestIdentity guest, CancellationToken ct)
    {
        var onAirSince = time.GetUtcNow() - OnAirLimit;
        return db.ExternalSearches
            .Of(guest)
            .CountAsync(search => search.IsSpent && (search.MediaIds != null || search.RequestedAt > onAirSince), ct);
    }

    /// <summary>Quantas restam, nunca menos que 0: o limite pode ter baixado no meio da noite.</summary>
    public async Task<int> CountLeftAsync(GuestIdentity guest, VenueRules rules, CancellationToken ct) =>
        Math.Max(0, rules.ExternalSearchesPerComanda - await CountUsedAsync(guest, ct).ConfigureAwait(false));

    /// <summary>
    /// A busca com as músicas que a comanda ainda pode pedir neste bar, na ordem do fornecedor. O resultado guardado vale para todos
    /// os bares: a regra de cada um entra só aqui, na leitura.
    /// </summary>
    public async Task<ExternalResults> ReadAsync(ExternalSearch search, GuestIdentity guest, VenueRules rules, CancellationToken ct)
    {
        var mediaIds = search.MediaIds ?? [];
        var songs = await db.Songs
            .Where(song => mediaIds.Contains(song.Item.MediaId) && song.Item.Playable && song.Item.Duration <= rules.MaxVideoDuration)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        // O vídeo de uma busca de karaokê é pedido como karaokê, mesmo que ninguém o tenha marcado ainda.
        var allowed = songs
            .Where(song => RequestRule.Allows(
                search.Karaoke ? song with { Item = song.Item with { Kind = MediaKind.Karaoke } } : song, rules))
            .Select(song => song.Item);
        var left = await CountLeftAsync(guest, rules, ct).ConfigureAwait(false);
        return new ExternalResults(
            search.Id,
            search.Text,
            [.. allowed.OrderBy(song => Array.IndexOf(mediaIds, song.MediaId)).Select(song => song.WithThumbnail())],
            left,
            search.Karaoke);
    }
}
