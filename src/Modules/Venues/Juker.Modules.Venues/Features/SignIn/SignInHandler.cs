using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.SignIn;

internal sealed class SignInHandler(
    VenuesDbContext db,
    IAttemptLimiter limiter,
    IPasswordHasher<StaffMember> hasher,
    UnknownStaff unknown,
    TimeProvider time) : ICommandHandler<SignInCommand, StaffSession>
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly AttemptRule NetworkRule = new("staff-network", 30, Window);
    private static readonly AttemptRule UserRule = new("staff-user", 5, Window);

    // O mesmo erro para usuário e senha: a resposta não diz quem é da equipe.
    private static readonly Error InvalidCredentials =
        new("INVALID_CREDENTIALS", "Usuário ou senha inválidos.", ErrorType.Unauthorized);

    private static readonly Error TooManyAttempts =
        new("TOO_MANY_ATTEMPTS", "Muitas tentativas. Tente em 15 minutos ou use os dados móveis.", ErrorType.TooManyRequests);

    public async Task<Result<StaffSession>> Handle(SignInCommand command, CancellationToken ct)
    {
        var userName = command.UserName.Trim().ToLowerInvariant();
        var userKey = $"{command.Network} {userName}";
        if (!TryReserve(command.Network, userKey))
        {
            return Result<StaffSession>.Failure(TooManyAttempts);
        }

        var found = await FindAsync(userName, ct).ConfigureAwait(false);
        var person = found ?? unknown.Person;
        var check = hasher.VerifyHashedPassword(person, person.PasswordHash, StaffPassword.Normalize(command.Password));
        if (found is null || check == PasswordVerificationResult.Failed)
        {
            return Result<StaffSession>.Failure(InvalidCredentials);
        }

        limiter.Release(NetworkRule, command.Network);
        limiter.Release(UserRule, userKey);

        var token = SessionToken.Create();
        var session = new PanelSession(SessionToken.Hash(token), person, time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<StaffSession>.Success(
            new StaffSession(new StaffIdentity(person.Id, person.VenueId, person.Name), token, session.ExpiresAt));
    }

    // Antes de conferir a senha: contada só depois, muitas ao mesmo tempo passariam do limite.
    private bool TryReserve(string network, string userKey)
    {
        if (!limiter.TryReserve(NetworkRule, network))
        {
            return false;
        }

        if (limiter.TryReserve(UserRule, userKey))
        {
            return true;
        }

        limiter.Release(NetworkRule, network);
        return false;
    }

    // Texto que não pode ser um usuário nem chega ao banco, que recusaria alguns com exceção.
    private async Task<StaffMember?> FindAsync(string userName, CancellationToken ct) =>
        OptionLimits.UserName(userName).IsSuccess
            ? await db.StaffOfAllVenues.AsNoTracking().SingleOrDefaultAsync(person => person.UserName == userName, ct).ConfigureAwait(false)
            : null;
}
