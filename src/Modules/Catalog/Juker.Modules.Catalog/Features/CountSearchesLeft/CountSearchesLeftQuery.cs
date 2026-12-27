using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Catalog.Features.CountSearchesLeft;

/// <summary>Quantas buscas fora do catálogo a comanda ainda tem nesta noite.</summary>
internal sealed record CountSearchesLeftQuery(GuestIdentity Guest) : IQuery<int>;
