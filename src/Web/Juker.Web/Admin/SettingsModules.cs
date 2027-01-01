using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Mvc;

namespace Juker.Web.Admin;

/// <summary>O que a página "Ajustes" lê e muda, para as rotas dela receberem de uma vez (<c>[AsParameters]</c>).</summary>
internal sealed record SettingsModules(
    [FromServices] IVenuesModule Venues,
    [FromServices] IStaffAccounts Staff,
    [FromServices] ICatalogModule Catalog,
    [FromServices] IPlaybackModule Playback)
{
    /// <summary>A página com as regras em vigor, sem aviso nem erro.</summary>
    public async Task<SettingsModel> ReadAsync(VenueId venue, CancellationToken ct)
    {
        var info = await Venues.FindAsync(venue, ct).ConfigureAwait(false);
        var rules = await Venues.GetRulesAsync(venue, ct).ConfigureAwait(false);
        var counts = await Catalog.CountByGenreAsync(venue, ct).ConfigureAwait(false);
        var banned = await Catalog.ListBannedAsync(venue, ct).ConfigureAwait(false);
        var player = await Playback.GetStatusAsync(venue, ct).ConfigureAwait(false);
        return new SettingsModel
        {
            Form = SettingsForm.Of(info!, rules),
            Genres = rules.Genres,
            Counts = counts,
            Banned = banned,
            TvConnected = player.Connected,
        };
    }
}
