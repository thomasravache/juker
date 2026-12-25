using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Sessions.Features.FindGuestSession;

/// <summary>De quem é a sessão deste código; nulo se ela não vale.</summary>
internal sealed record FindGuestSessionQuery(string Token) : IQuery<GuestIdentity?>
{
    /// <summary>Só o nome: o código da sessão não pode ir para o log.</summary>
    public override string ToString() => nameof(FindGuestSessionQuery);
}
