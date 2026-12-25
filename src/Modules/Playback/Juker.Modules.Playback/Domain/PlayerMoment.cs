using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>Um instante num bar e as regras que valem nele.</summary>
internal sealed record PlayerMoment(VenueRules Rules, DateTimeOffset Now);
