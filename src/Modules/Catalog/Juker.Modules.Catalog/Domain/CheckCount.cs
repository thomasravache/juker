namespace Juker.Modules.Catalog.Domain;

/// <summary>A conta de uma conferência. Cada música entra em uma das três últimas, ou em nenhuma.</summary>
/// <param name="Checked">Quantas foram conferidas.</param>
/// <param name="Left">Quantas saíram do ar.</param>
/// <param name="Returned">Quantas voltaram a tocar.</param>
/// <param name="Changed">Quantas só mudaram de título, artista ou duração.</param>
public sealed record CheckCount(int Checked, int Left, int Returned, int Changed);
