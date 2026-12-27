using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Venues.Features.AcceptTerms;

internal sealed class AcceptTermsHandler(VenuesDbContext db, TimeProvider time, ILogger<AcceptTermsHandler> logger)
    : ICommandHandler<AcceptTermsCommand, bool>
{
    private static readonly Error Outdated = new("TERMS_OUTDATED", "O texto mudou. Leia de novo antes de aceitar.", ErrorType.Conflict);

    // Sem o nome, que é dado pessoal: ele fica só no aceite.
    private static readonly Action<ILogger, Guid, Guid, int, Exception?> LogAccepted = LoggerMessage.Define<Guid, Guid, int>(
        LogLevel.Information, new EventId(1, nameof(LogAccepted)), "Termos de uso aceitos no bar {VenueId} por {StaffId}. Versão: {Version}");

    public async Task<Result<bool>> Handle(AcceptTermsCommand command, CancellationToken ct)
    {
        if (command.Version != VenueTerms.CurrentVersion)
        {
            return Result<bool>.Failure(Outdated);
        }

        var staff = command.Staff;
        var isFirst = await db.AcceptTermsAsync(staff.Venue, command.Version, staff.Name, time.GetUtcNow(), ct).ConfigureAwait(false);
        if (isFirst)
        {
            LogAccepted(logger, staff.Venue.Value, staff.StaffId, command.Version, null);
        }

        return Result<bool>.Success(isFirst);
    }
}
