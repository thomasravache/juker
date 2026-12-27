using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Catalog.Features.MarkKaraoke;

/// <summary>A comanda pediu esta música de uma busca de karaokê. Devolve se o tipo dela mudou.</summary>
internal sealed record MarkKaraokeCommand(GuestIdentity Guest, Guid MediaId) : ICommand<bool>;
