using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.AcceptTerms;

/// <summary>Aceita esta versão dos termos em nome do bar desta pessoa. Devolve se o aceite que ficou é este.</summary>
internal sealed record AcceptTermsCommand(StaffIdentity Staff, int Version) : ICommand<bool>;
