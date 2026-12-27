namespace Juker.Modules.Catalog.Contracts;

/// <summary>A situação das músicas importadas, vista por um bar.</summary>
/// <param name="Songs">Quantas são.</param>
/// <param name="Unplayable">As que não tocam neste bar: fora do ar ou vetadas nele.</param>
/// <param name="OldestCheck">A conferência mais antiga entre elas; nulo se não há nenhuma.</param>
public sealed record CatalogHealth(int Songs, int Unplayable, DateTimeOffset? OldestCheck);
