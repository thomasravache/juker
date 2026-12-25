using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Código da TV e entradas das comandas em memória.</summary>
public sealed class FakeSessions : ISessionsModule
{
    /// <summary>Abre uma sessão para este cliente e devolve o código dela.</summary>
    public string Open(GuestIdentity guest) => throw new NotImplementedException();

    public Task<VenuePin> GetPinAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result<GuestSession>> EnterAsync(EntryAttempt attempt, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<GuestIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task LeaveAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task ResetAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();
}
