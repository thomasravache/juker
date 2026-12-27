using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Queue.Features.ListByDevice;

/// <summary>As músicas que este aparelho pediu neste bar nos últimos 30 dias, com qualquer comanda e de qualquer noite.</summary>
internal sealed record ListByDeviceQuery(GuestIdentity Guest, int Limit) : IQuery<IReadOnlyList<MediaItem>>;
