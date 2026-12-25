using System.Security.Cryptography;
using System.Text;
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
        var userKey = $"{command.Network} {KeyOf(userName)}";
        if (!TryReserve(command.Network, userKey))
        {
            return Result<StaffSession>.Failure(TooManyAttempts);
        }

        StaffMember? found;
        try
        {
            found = await FindAsync(userName, ct).ConfigureAwait(false);
        }
        catch
        {
            // A senha nem foi conferida: falha do banco ou pedido cancelado não é tentativa errada.
            Release(command.Network, userKey);
            throw;
        }

        var person = found ?? unknown.Person;
        var check = hasher.VerifyHashedPassword(person, person.PasswordHash, StaffPassword.Normalize(command.Password));
        if (found is null || check == PasswordVerificationResult.Failed)
        {
            return Result<StaffSession>.Failure(InvalidCredentials);
        }

        Release(command.Network, userKey);

        var token = SessionToken.Create();
        var session = new PanelSession(SessionToken.Hash(token), person, time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<StaffSession>.Success(
            new StaffSession(new StaffIdentity(person.Id, person.VenueId, person.Name), token, session.ExpiresAt));
    }

    // O limite guarda a chave na memória: texto maior que um usuário entra como hash, que ainda separa um do outro.
    private static string KeyOf(string userName) => userName.Length <= OptionLimits.MaxUserNameLength
        ? userName
        : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(userName)));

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

    private void Release(string network, string userKey)
    {
        limiter.Release(NetworkRule, network);
        limiter.Release(UserRule, userKey);
    }

    // Texto que não pode ser um usuário nem chega ao banco, que recusaria alguns com exceção.
    private async Task<StaffMember?> FindAsync(string userName, CancellationToken ct) =>
        OptionLimits.UserName(userName).IsSuccess
            ? await db.StaffOfAllVenues.AsNoTracking().SingleOrDefaultAsync(person => person.UserName == userName, ct).ConfigureAwait(false)
            : null;
}
