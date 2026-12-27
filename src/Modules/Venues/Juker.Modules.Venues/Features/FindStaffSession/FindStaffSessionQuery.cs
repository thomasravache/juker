using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.FindStaffSession;

/// <summary>De quem é a sessão deste código; nulo se ela não vale.</summary>
internal sealed record FindStaffSessionQuery(string Token) : IQuery<StaffIdentity?>
{
    /// <summary>Só o nome: o código da sessão não pode ir para o log.</summary>
    public override string ToString() => nameof(FindStaffSessionQuery);
}
