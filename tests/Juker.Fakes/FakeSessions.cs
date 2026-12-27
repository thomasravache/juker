using System.Globalization;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Código da TV e entradas das comandas em memória, sem limite de tentativas nem de troca de comanda.</summary>
public sealed class FakeSessions(TimeProvider time, IServiceScopeFactory scopes) : ISessionsModule
{
    private static readonly TimeSpan PinLifetime = TimeSpan.FromMinutes(15);

    private readonly Lock _lock = new();
    private readonly Dictionary<VenueId, List<VenuePin>> _pins = [];
    private readonly Dictionary<string, GuestIdentity> _sessions = new(StringComparer.Ordinal);

    // Todas as entradas, também as de quem já saiu.
    private readonly List<GuestIdentity> _entries = [];
    private int _lastCode;

    /// <summary>Abre uma sessão para este cliente e devolve o código dela. Vale enquanto for a noite do cliente.</summary>
    public string Open(GuestIdentity guest)
    {
        var token = Guid.NewGuid().ToString("N");
        lock (_lock)
        {
            _sessions[token] = guest;
            _entries.Add(guest);
        }

        return token;
    }

    public Task<VenuePin> GetPinAsync(VenueId venue, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var now = time.GetUtcNow();
            if (!_pins.TryGetValue(venue, out var pins))
            {
                pins = [];
                _pins[venue] = pins;
            }

            if (pins.LastOrDefault() is not { } pin || now >= pin.ExpiresAt)
            {
                // Em sequência, e não sorteado: o código novo é sempre diferente do anterior e do de outro bar.
                _lastCode = (_lastCode + 1) % 10_000;
                pin = new VenuePin(_lastCode.ToString("D4", CultureInfo.InvariantCulture), Guid.NewGuid().ToString("N"), now + PinLifetime);
                pins.Add(pin);
            }

            return Task.FromResult(pin);
        }
    }

    public async Task<Result<GuestSession>> EnterAsync(EntryAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var rules = await scopes.GetRulesAsync(attempt.Venue, cancellationToken);
        if (!rules.AcceptsComanda(attempt.Comanda))
        {
            return Result<GuestSession>.Failure(
                new Error("COMANDA_OUT_OF_RANGE", "Comanda inválida. Confira o número na sua comanda.", ErrorType.Validation));
        }

        // Conferir o código e abrir a sessão é uma coisa só: um ResetAsync no meio não deixa passar o código antigo.
        lock (_lock)
        {
            var now = time.GetUtcNow();
            var code = attempt.Code.Trim();

            // O par que a TV já trocou ainda vale por mais um período.
            if (!_pins.GetValueOrDefault(attempt.Venue, []).Exists(pin => now < pin.ExpiresAt + PinLifetime
                && (string.Equals(code, pin.Code, StringComparison.Ordinal) || string.Equals(code, pin.Pass, StringComparison.Ordinal))))
            {
                return Result<GuestSession>.Failure(new Error(
                    "PIN_INVALID", "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar.", ErrorType.Unauthorized));
            }

            CloseSessions(open => open.Venue == attempt.Venue && open.DeviceId == attempt.DeviceId);
            var guest = new GuestIdentity(attempt.Venue, rules.NightOf(now), attempt.Comanda, attempt.DeviceId);
            return Result<GuestSession>.Success(new GuestSession(guest, Open(guest), rules.NightEndsAt(now)));
        }
    }

    public async Task<GuestIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken)
    {
        GuestIdentity? guest;
        lock (_lock)
        {
            guest = _sessions.GetValueOrDefault(token);
        }

        if (guest is null)
        {
            return null;
        }

        var rules = await scopes.GetRulesAsync(guest.Venue, cancellationToken);
        return rules.NightOf(time.GetUtcNow()) == guest.Night ? guest : null;
    }

    public Task LeaveAsync(string token, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _sessions.Remove(token);
        }

        return Task.CompletedTask;
    }

    public Task ResetAsync(VenueId venue, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _pins.Remove(venue);
            CloseSessions(open => open.Venue == venue);
        }

        return Task.CompletedTask;
    }

    public Task<int> CountComandasAsync(VenueId venue, DateOnly night, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_entries.Where(entry => entry.Venue == venue && entry.Night == night).DistinctBy(entry => entry.Comanda).Count());
        }
    }

    public Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            CloseSessions(IsForgotten);
            return Task.FromResult(_entries.RemoveAll(IsForgotten));
        }

        bool IsForgotten(GuestIdentity entry) => entry.Venue == venue && entry.Night == night && entry.Comanda == comanda;
    }

    private void CloseSessions(Func<GuestIdentity, bool> match)
    {
        foreach (var token in _sessions.Where(session => match(session.Value)).Select(session => session.Key).ToList())
        {
            _sessions.Remove(token);
        }
    }
}
