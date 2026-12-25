namespace Juker.Modules.Playback.Contracts;

/// <summary>TV recém-conectada. O Token vai só para o cookie; o banco guarda o hash.</summary>
public sealed record TvSession(TvIdentity Tv, string Token, DateTimeOffset ExpiresAt);
