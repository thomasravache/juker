namespace Juker.Modules.Catalog.Features.ImportSongs;

/// <summary>O que a importação fez.</summary>
/// <param name="HousePlaylist">O tamanho da playlist da casa do bar, com as vetadas; nulo sem bar.</param>
internal sealed record ImportedSongs(int Added, int Updated, int? HousePlaylist);
