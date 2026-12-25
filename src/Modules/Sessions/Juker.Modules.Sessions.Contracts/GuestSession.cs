namespace Juker.Modules.Sessions.Contracts;

/// <summary>Sessão recém-aberta. O Token vai só para o cookie; o banco guarda o hash.</summary>
public sealed record GuestSession(GuestIdentity Guest, string Token, DateTimeOffset ExpiresAt);
