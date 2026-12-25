using Juker.SharedKernel;

namespace Juker.Modules.Venues.Contracts;

/// <summary>Pessoa da equipe com sessão válida no painel do bar.</summary>
public sealed record StaffIdentity(Guid StaffId, VenueId Venue, string Name);
