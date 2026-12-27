using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.ListVotesAgainst;

/// <summary>Quem votou contra o que espera, na ordem da fila, e contra os últimos que saíram pelos votos nesta noite.</summary>
internal sealed record ListVotesAgainstQuery(VenueId Venue) : IQuery<IReadOnlyList<VotesAgainst>>;
