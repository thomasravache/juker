using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Queue.Domain;

/// <summary>Um instante num bar: as regras que valem e a noite, sempre pelo relógio e nunca pela identidade de quem chama.</summary>
internal sealed record NightMoment(VenueRules Rules, DateTimeOffset Now)
{
    public DateOnly Night { get; } = Rules.NightOf(Now);
}
