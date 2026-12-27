using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Juker.Web.Guest;

/// <summary>O que as telas do cliente leem e mudam, para as rotas delas receberem de uma vez (<c>[AsParameters]</c>).</summary>
internal sealed record GuestModules(
    [FromServices] IVenuesModule Venues,
    [FromServices] ISessionsModule Sessions,
    [FromServices] ICatalogModule Catalog,
    [FromServices] IExternalCatalog Externals,
    [FromServices] IQueueModule Queue,
    [FromServices] IComandaBlocks Blocks,
    [FromServices] IPlaybackModule Playback,
    [FromServices] TimeProvider Time)
{
    /// <summary>O bar agora, para este aparelho. São só leituras: o trecho ao vivo as repete a cada 4 s em todo celular.</summary>
    public async Task<GuestModel> ReadAsync(GuestIdentity guest, CancellationToken ct)
    {
        var venue = await Venues.FindAsync(guest.Venue, ct).ConfigureAwait(false);
        var rules = await Venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        var isBlocked = await Blocks.IsBlockedAsync(guest.Venue, guest.Comanda, ct).ConfigureAwait(false);
        var player = await Playback.GetStatusAsync(guest.Venue, ct).ConfigureAwait(false);
        var queue = await Queue.GetAsync(guest.Venue, ct).ConfigureAwait(false);
        return new GuestModel
        {
            Venue = venue!,
            Guest = guest,
            Rules = rules,
            IsBlocked = isBlocked,
            Player = player,
            Queue = queue,
        };
    }
}
