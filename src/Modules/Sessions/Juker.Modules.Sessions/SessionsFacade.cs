using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Sessions.Features.CountComandas;
using Juker.Modules.Sessions.Features.Enter;
using Juker.Modules.Sessions.Features.FindGuestSession;
using Juker.Modules.Sessions.Features.ForgetComanda;
using Juker.Modules.Sessions.Features.GetPin;
using Juker.Modules.Sessions.Features.Leave;
using Juker.Modules.Sessions.Features.ResetVenue;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions;

/// <summary>
/// O <see cref="ISessionsModule"/> das telas e do host. Quem recebe o bar o escolhe para a requisição; quem só tem o código
/// da sessão não escolhe nenhum, e é a resposta que diz qual é.
/// </summary>
internal sealed class SessionsFacade(
    TenantScope tenant,
    IQueryHandler<GetPinQuery, VenuePin> getPin,
    ICommandHandler<EnterCommand, GuestSession> enter,
    IQueryHandler<FindGuestSessionQuery, GuestIdentity?> findSession,
    ICommandHandler<LeaveCommand, bool> leave,
    ICommandHandler<ResetVenueCommand, int> reset,
    IQueryHandler<CountComandasQuery, int> countComandas,
    ICommandHandler<ForgetComandaCommand, int> forget) : ISessionsModule
{
    public async Task<VenuePin> GetPinAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await getPin.Handle(new GetPinQuery(venue), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task<Result<GuestSession>> EnterAsync(EntryAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        tenant.Use(attempt.Venue);
        return enter.Handle(new EnterCommand(attempt), cancellationToken);
    }

    public async Task<GuestIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) =>
        (await findSession.Handle(new FindGuestSessionQuery(token), cancellationToken).ConfigureAwait(false)).Value;

    public Task LeaveAsync(string token, CancellationToken cancellationToken) =>
        leave.Handle(new LeaveCommand(token), cancellationToken);

    public Task ResetAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return reset.Handle(new ResetVenueCommand(venue), cancellationToken);
    }

    public async Task<int> CountComandasAsync(VenueId venue, DateOnly night, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await countComandas.Handle(new CountComandasQuery(night), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await forget.Handle(new ForgetComandaCommand(night, comanda), cancellationToken).ConfigureAwait(false)).Value;
    }
}
