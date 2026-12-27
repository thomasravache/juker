namespace Juker.Modules.Catalog.Domain;

/// <summary>Um grupo de músicas depois da conferência.</summary>
/// <param name="Songs">As músicas que foram pedidas, e só elas, como ficaram.</param>
/// <param name="Count">A conta do grupo.</param>
public sealed record CheckedGroup(IReadOnlyList<CheckedSong> Songs, CheckCount Count);
