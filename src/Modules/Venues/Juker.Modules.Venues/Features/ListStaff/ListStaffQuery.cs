using Juker.Infrastructure;

namespace Juker.Modules.Venues.Features.ListStaff;

/// <summary>A equipe do bar da requisição, em ordem de usuário.</summary>
internal sealed record ListStaffQuery : IQuery<IReadOnlyList<StaffLine>>;
