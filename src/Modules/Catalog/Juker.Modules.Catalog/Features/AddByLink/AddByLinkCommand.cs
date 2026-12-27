using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Catalog.Features.AddByLink;

/// <summary>Acha a música do link que a comanda colou.</summary>
/// <param name="Link">O link como foi colado.</param>
internal sealed record AddByLinkCommand(GuestIdentity Guest, string Link) : ICommand<MediaItem>;
