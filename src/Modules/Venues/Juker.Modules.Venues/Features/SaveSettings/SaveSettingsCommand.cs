using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.SaveSettings;

/// <summary>Troca o nome e as regras do bar desta pessoa. Devolve se alguma coisa mudou.</summary>
internal sealed record SaveSettingsCommand(StaffIdentity Staff, VenueSettings Settings) : ICommand<bool>;
