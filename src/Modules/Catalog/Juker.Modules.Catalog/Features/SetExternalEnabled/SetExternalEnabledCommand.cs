using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.SetExternalEnabled;

/// <summary>O bar passa a aceitar, ou não, músicas de fora do catálogo. Devolve se alguma coisa mudou.</summary>
internal sealed record SetExternalEnabledCommand(VenueId Venue, bool Enabled) : ICommand<bool>;
