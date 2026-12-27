namespace Juker.Modules.Catalog.Domain;

/// <summary>Um grupo de músicas depois da conferência.</summary>
/// <param name="Songs">As músicas pedidas que deu para conferir, e só elas, como ficaram.</param>
/// <param name="Count">A conta do grupo.</param>
public sealed record CheckedGroup(IReadOnlyList<CheckedSong> Songs, CheckCount Count);
