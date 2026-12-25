using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Features.SaveStaff;

/// <summary>Cria a pessoa no bar ou gera senha nova para ela. Sem nome, o que ela tem continua.</summary>
internal sealed record SaveStaffCommand(VenueId Venue, string UserName, string? Name) : ICommand<SavedStaff>;
