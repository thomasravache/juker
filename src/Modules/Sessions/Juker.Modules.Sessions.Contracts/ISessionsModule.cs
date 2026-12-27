using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Contracts;

/// <summary>Código da TV e entrada das comandas.</summary>
public interface ISessionsModule
{
    Task<VenuePin> GetPinAsync(VenueId venue, CancellationToken cancellationToken);

    Task<Result<GuestSession>> EnterAsync(EntryAttempt attempt, CancellationToken cancellationToken);

    /// <summary>De quem é a sessão, ou null se o código não existe, a noite virou ou ela foi encerrada.</summary>
    Task<GuestIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken);

    Task LeaveAsync(string token, CancellationToken cancellationToken);

    /// <summary>Encerra todas as entradas do bar e troca o código e o passe na hora.</summary>
    Task ResetAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>Quantas comandas diferentes entraram naquela noite, também as que já saíram.</summary>
    Task<int> CountComandasAsync(VenueId venue, DateOnly night, CancellationToken cancellationToken);

    /// <summary>Apaga as entradas da comanda naquela noite e devolve quantas.</summary>
    Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken);
}
