using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Catalog.Features.SearchOutside;

/// <summary>Busca fora do catálogo em nome da comanda.</summary>
/// <param name="Text">O texto como foi digitado.</param>
/// <param name="Karaoke">Se é para achar a versão karaokê.</param>
internal sealed record SearchOutsideCommand(GuestIdentity Guest, string Text, bool Karaoke) : ICommand<ExternalResults>;
