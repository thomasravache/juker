using Juker.Modules.Venues.Cli;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.SaveVenue;

/// <summary>O que o comando fez e como o bar ficou.</summary>
internal sealed record SavedVenue(VenueOutcome Outcome, VenueInfo Venue, VenueRules Rules);
