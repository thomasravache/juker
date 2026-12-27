namespace Juker.Modules.Venues.Contracts;

/// <summary>Os termos em vigor e o aceite deste bar para esta versão, se houver.</summary>
/// <param name="AcceptedBy">O nome de quem aceitou, como era na hora.</param>
public sealed record VenueTerms(int Version, string? AcceptedBy, DateTimeOffset? AcceptedAt)
{
    /// <summary>A versão do texto que a página mostra. Mudou o texto, ela sobe, e cada bar aceita de novo.</summary>
    public const int CurrentVersion = 1;

    public bool Accepted => AcceptedAt is not null;
}
