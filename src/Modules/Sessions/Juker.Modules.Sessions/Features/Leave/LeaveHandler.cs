using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Features.Leave;

internal sealed class LeaveHandler(SessionsDbContext db) : ICommandHandler<LeaveCommand, bool>
{
    public async Task<Result<bool>> Handle(LeaveCommand command, CancellationToken ct)
    {
        var tokenHash = SessionToken.Hash(command.Token);
        var ended = await db.EntriesOfAllVenues
            .Where(entry => entry.TokenHash == tokenHash)
            .EndSessionsAsync(ct)
            .ConfigureAwait(false);
        return Result<bool>.Success(ended > 0);
    }
}
