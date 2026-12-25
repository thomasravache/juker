using Juker.Infrastructure;
using Juker.Modules.Playback.Domain;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.Sync;

/// <summary>Uma batida da TV: o que ela conta e, na resposta, o que tocar.</summary>
/// <param name="Venue">O bar da sessão da TV.</param>
/// <param name="Beat">O que a TV contou.</param>
/// <param name="Site">O endereço do site, sem barra no fim.</param>
internal sealed record SyncCommand(VenueId Venue, Beat Beat, string Site) : ICommand<SyncReply>;
