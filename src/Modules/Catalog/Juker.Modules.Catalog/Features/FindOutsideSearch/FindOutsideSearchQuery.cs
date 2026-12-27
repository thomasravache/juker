using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Catalog.Features.FindOutsideSearch;

/// <summary>Uma busca já feita pela comanda nesta noite, ou nulo.</summary>
internal sealed record FindOutsideSearchQuery(GuestIdentity Guest, Guid SearchId) : IQuery<ExternalResults?>;
