using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Contracts;

/// <summary>Cliente que entrou: a comanda dele, nesta noite, neste bar, por este aparelho.</summary>
public sealed record GuestIdentity(VenueId Venue, DateOnly Night, int Comanda, Guid DeviceId);
