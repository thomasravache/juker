using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.GetNightSummary;

/// <summary>O que se pediu e o que tocou numa noite do bar.</summary>
/// <param name="Night">Nula é a noite em que o resumo abre.</param>
internal sealed record GetNightSummaryQuery(VenueId Venue, DateOnly? Night) : IQuery<NightSummary>;
