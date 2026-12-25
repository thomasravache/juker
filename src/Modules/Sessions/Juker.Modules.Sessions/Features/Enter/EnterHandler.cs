using System.Security.Cryptography;
using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Sessions.Domain;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Features.Enter;

internal sealed class EnterHandler(
    SessionsDbContext db,
    VenueSecrets secrets,
    IVenuesModule venues,
    IAttemptLimiter limiter,
    TimeProvider time) : ICommandHandler<EnterCommand, GuestSession>
{
    private static readonly TimeSpan ShortWindow = TimeSpan.FromMinutes(10);
    private static readonly AttemptRule DeviceRule = new("guest-device", 5, ShortWindow);
    private static readonly AttemptRule NetworkRule = new("guest-network", 60, ShortWindow);
    private static readonly AttemptRule VenueRule = new("guest-venue", 300, TimeSpan.FromHours(12));

    private static readonly Error ComandaOutOfRange =
        new("COMANDA_OUT_OF_RANGE", "Comanda inválida. Confira o número na sua comanda.", ErrorType.Validation);

    private static readonly Error TooManyAttempts = new(
        "TOO_MANY_ATTEMPTS",
        "Muitas tentativas. Tente de novo em alguns minutos ou leia o QR Code da TV.",
        ErrorType.TooManyRequests);

    private static readonly Error PinInvalid = new(
        "PIN_INVALID", "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar.", ErrorType.Unauthorized);

    public async Task<Result<GuestSession>> Handle(EnterCommand command, CancellationToken ct)
    {
        var attempt = command.Attempt;
        var rules = await venues.GetRulesAsync(attempt.Venue, ct).ConfigureAwait(false);
        if (!rules.AcceptsComanda(attempt.Comanda))
        {
            return Result<GuestSession>.Failure(ComandaOutOfRange);
        }

        var now = time.GetUtcNow();
        while (true)
        {
            // Conferido sem a vez do bar: quem erra de propósito não atrasa quem está entrando.
            var secret = await secrets.GetAsync(attempt.Venue, ct).ConfigureAwait(false);
            if (Refuse(attempt, secret, now) is { } refusal)
            {
                return Result<GuestSession>.Failure(refusal);
            }

            // Nulo: o bar recomeçou depois da conferência, e ela é refeita com o segredo novo.
            if (await OpenAsync(attempt, secret, rules, now, ct).ConfigureAwait(false) is { } result)
            {
                return result;
            }
        }
    }

    private static Error DeviceComandaLimit(int last) => new(
        "DEVICE_COMANDA_LIMIT",
        $"Este aparelho já trocou de comanda hoje. Entre com a comanda {last} ou peça pelo celular de outra pessoa.",
        ErrorType.BusinessRule);

    // Entre reservar e devolver nada espera nem falha: só a tentativa errada fica contada, e a certa ocupa o limite por um
    // instante, sem fechar a porta para quem entra junto.
    private Error? Refuse(EntryAttempt attempt, byte[] secret, DateTimeOffset now)
    {
        var text = attempt.Code.Trim();
        if (TvPin.AcceptsPass(secret, now, text))
        {
            return null;
        }

        (AttemptRule Rule, string Key)[] limits =
        [
            (DeviceRule, attempt.DeviceId.ToString()),
            (NetworkRule, attempt.Network),
            (VenueRule, attempt.Venue.Value.ToString()),
        ];

        // Antes de conferir o código: contada só depois, muitas ao mesmo tempo passariam do limite.
        var reserved = limits.TakeWhile(limit => limiter.TryReserve(limit.Rule, limit.Key)).ToList();
        var full = reserved.Count < limits.Length;
        if (!full && !TvPin.AcceptsCode(secret, now, text))
        {
            return PinInvalid;
        }

        foreach (var (rule, key) in reserved)
        {
            limiter.Release(rule, key);
        }

        return full ? TooManyAttempts : null;
    }

    private async Task<Result<GuestSession>?> OpenAsync(
        EntryAttempt attempt, byte[] checkedSecret, VenueRules rules, DateTimeOffset now, CancellationToken ct)
    {
        var night = rules.NightOf(now);
        var token = SessionToken.Create();
        var entry = new GuestEntry(attempt.Venue, night, attempt.Comanda, attempt.DeviceId, SessionToken.Hash(token), now);

        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForTurnAsync(attempt.Venue, ct).ConfigureAwait(false);
            if (!CryptographicOperations.FixedTimeEquals(await db.ReadSecretAsync(ct).ConfigureAwait(false), checkedSecret))
            {
                return null;
            }

            var ofDevice = db.Entries.Where(previous => previous.DeviceId == attempt.DeviceId);
            var accepted = await ofDevice
                .Where(previous => previous.Night == night)
                .OrderBy(previous => previous.Id)
                .Select(previous => previous.Comanda)
                .ToListAsync(ct)
                .ConfigureAwait(false);
            if (!ComandaSwitch.Allows(accepted, attempt.Comanda))
            {
                return Result<GuestSession>.Failure(DeviceComandaLimit(accepted[^1]));
            }

            await ofDevice.EndSessionsAsync(ct).ConfigureAwait(false);
            db.Entries.Add(entry);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }

        return Result<GuestSession>.Success(new GuestSession(
            new GuestIdentity(attempt.Venue, night, attempt.Comanda, attempt.DeviceId), token, rules.NightEndsAt(now)));
    }
}
