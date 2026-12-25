#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0013): lança NotImplementedException até a implementação
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions;

/// <summary>O <see cref="ISessionsModule"/> das telas e do host.</summary>
internal sealed class SessionsFacade : ISessionsModule
{
    public Task<VenuePin> GetPinAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result<GuestSession>> EnterAsync(EntryAttempt attempt, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<GuestIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task LeaveAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task ResetAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();
}
