using System.Globalization;
using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Venues.Features.ChangePassword;

internal sealed class ChangePasswordHandler(
    VenuesDbContext db,
    IAttemptLimiter limiter,
    IIdGenerator ids,
    IPasswordHasher<StaffMember> hasher,
    ILogger<ChangePasswordHandler> logger) : ICommandHandler<ChangePasswordCommand, string>
{
    private static readonly AttemptRule PersonRule = new("staff-password", 5, TimeSpan.FromMinutes(15));

    private static readonly Error Wrong = new("PASSWORD_WRONG", "A senha atual não confere.", ErrorType.Unauthorized);

    private static readonly Error TooManyAttempts =
        new("TOO_MANY_ATTEMPTS", "Muitas tentativas. Tente de novo em 15 minutos.", ErrorType.TooManyRequests);

    private static readonly Action<ILogger, Guid, Guid, Exception?> LogChanged = LoggerMessage.Define<Guid, Guid>(
        LogLevel.Information, new EventId(1, nameof(LogChanged)), "Senha trocada no bar {VenueId} por {StaffId}");

    public async Task<Result<string>> Handle(ChangePasswordCommand command, CancellationToken ct)
    {
        // Antes de conferir a senha: contada só depois, muitas ao mesmo tempo passariam do limite.
        var person = command.Staff.StaffId.ToString("N", CultureInfo.InvariantCulture);
        if (!limiter.TryReserve(PersonRule, person))
        {
            return Result<string>.Failure(TooManyAttempts);
        }

        Result<string> changed;
        try
        {
            changed = await ChangeAsync(command, ct).ConfigureAwait(false);
        }
        catch
        {
            // Falha do banco ou pedido cancelado não é senha errada: a errada volta como recusa, e não como exceção.
            limiter.Release(PersonRule, person);
            throw;
        }

        if (changed.IsSuccess)
        {
            limiter.Release(PersonRule, person);
            LogChanged(logger, command.Staff.Venue.Value, command.Staff.StaffId, null);
        }

        return changed;
    }

    private async Task<Result<string>> ChangeAsync(ChangePasswordCommand command, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // Duas trocas juntas, ou uma com o comando staff: a segunda já confere a senha que a primeira deixou.
            await db.WaitForOtherCommandsAsync(ct).ConfigureAwait(false);

            var person = await db.Staff.SingleAsync(person => person.Id == command.Staff.StaffId, ct).ConfigureAwait(false);
            var check = hasher.VerifyHashedPassword(person, person.PasswordHash, StaffPassword.Normalize(command.Current));
            if (check == PasswordVerificationResult.Failed)
            {
                return Result<string>.Failure(Wrong);
            }

            // Só a sessão que ainda vale: uma encerrada por outra troca não volta.
            var tokenHash = SessionToken.Hash(command.KeepToken);
            var kept = await db.Sessions
                .SingleOrDefaultAsync(
                    session => session.TokenHash == tokenHash && session.StaffId == person.Id && session.PasswordId == person.PasswordId, ct)
                .ConfigureAwait(false);

            // Com a senha nova, as sessões abertas com a anterior deixam de valer; a que fica passa para a nova.
            var password = StaffPassword.Generate();
            person.SetPassword(ids.NewId(), hasher.HashPassword(person, StaffPassword.Normalize(password)));
            kept?.KeepAfterChange(person);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return Result<string>.Success(password);
        }
    }
}
