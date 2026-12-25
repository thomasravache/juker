using Juker.Infrastructure;
using Juker.Modules.Venues.Domain;

namespace Juker.Modules.Venues.Features.SaveVenue;

/// <summary>Cria o bar ou muda nele só o que foi informado; sem mudança nenhuma, devolve como ele está.</summary>
internal sealed record SaveVenueCommand(string Slug, VenueChanges Changes) : ICommand<SavedVenue>;
