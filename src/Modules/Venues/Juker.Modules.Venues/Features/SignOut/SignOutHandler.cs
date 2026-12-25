using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.SignOut;

internal sealed class SignOutHandler(VenuesDbContext db) : ICommandHandler<SignOutCommand, bool>
{
    public async Task<Result<bool>> Handle(SignOutCommand command, CancellationToken ct)
    {
        var tokenHash = SessionToken.Hash(command.Token);
        var ended = await db.SessionsOfAllVenues
            .Where(session => session.TokenHash == tokenHash)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);
        return Result<bool>.Success(ended > 0);
    }
}
