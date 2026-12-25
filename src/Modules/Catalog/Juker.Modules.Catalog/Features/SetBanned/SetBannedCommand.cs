using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.SetBanned;

/// <summary>Veta ou libera a música no bar. Devolve se alguma coisa mudou.</summary>
internal sealed record SetBannedCommand(VenueId Venue, Guid MediaId, bool Banned) : ICommand<bool>;
