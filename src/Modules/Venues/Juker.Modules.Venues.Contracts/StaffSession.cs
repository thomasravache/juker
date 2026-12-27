namespace Juker.Modules.Venues.Contracts;

/// <summary>Sessão recém-aberta. O Token vai só para o cookie; o banco guarda o hash.</summary>
public sealed record StaffSession(StaffIdentity Staff, string Token, DateTimeOffset ExpiresAt)
{
    /// <summary>Só o nome: o código da sessão não pode ir para o log.</summary>
    public override string ToString() => nameof(StaffSession);
}
