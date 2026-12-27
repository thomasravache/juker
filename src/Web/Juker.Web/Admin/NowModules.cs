using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Juker.Web.Admin;

/// <summary>O que a tela "Agora" lê e muda, para as rotas dela receberem de uma vez (<c>[AsParameters]</c>).</summary>
internal sealed record NowModules(
    [FromServices] IVenuesModule Venues,
    [FromServices] ISessionsModule Sessions,
    [FromServices] ICatalogModule Catalog,
    [FromServices] IExternalCatalog Externals,
    [FromServices] IQueueModule Queue,
    [FromServices] IComandaBlocks Blocks,
    [FromServices] IPlaybackModule Playback,
    [FromServices] IConfiguration Configuration,
    [FromServices] TimeProvider Time)
{
    /// <summary>O bar agora. São só leituras: o trecho ao vivo as repete a cada 3 s em todo painel aberto.</summary>
    public async Task<NowModel> ReadAsync(VenueId venue, HostString requested, CancellationToken ct)
    {
        var rules = await Venues.GetRulesAsync(venue, ct).ConfigureAwait(false);
        var pin = await Sessions.GetPinAsync(venue, ct).ConfigureAwait(false);
        var player = await Playback.GetStatusAsync(venue, ct).ConfigureAwait(false);
        var queue = await Queue.GetAsync(venue, ct).ConfigureAwait(false);
        var votesAgainst = await Queue.ListVotesAgainstAsync(venue, ct).ConfigureAwait(false);
        var blocked = await Blocks.ListAsync(venue, ct).ConfigureAwait(false);
        var house = await Catalog.GetHousePlaylistAsync(venue, ct).ConfigureAwait(false);
        var hasExternals = Externals.IsConfigured && rules.ExternalSearchesPerComanda > 0;
        bool? acceptsExternals = hasExternals ? await Externals.IsEnabledAsync(venue, ct).ConfigureAwait(false) : null;
        return new NowModel
        {
            At = Time.GetUtcNow(),
            TimeZoneId = rules.TimeZoneId,
            Address = NowModel.AddressOf(Configuration["Juker:PublicUrl"], requested),
            TvCode = pin.Code,
            Player = player,
            Queue = queue,
            VotesAgainst = votesAgainst,
            BlockedComandas = blocked,
            HasHousePlaylist = house.Count > 0,
            AcceptsExternalSongs = acceptsExternals,
        };
    }
}
