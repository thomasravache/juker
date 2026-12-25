using Juker.Modules.Catalog.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Catálogo e playlist da casa em memória.</summary>
public sealed class FakeCatalog : ICatalogModule
{
    /// <summary>Acrescenta uma música, que vale para todos os bares.</summary>
    public void Add(MediaItem media) => throw new NotImplementedException();

    /// <summary>Define a playlist da casa do bar, pelos códigos dos vídeos no fornecedor e nesta ordem.</summary>
    public void SetHousePlaylist(VenueId venue, params string[] videoIds) => throw new NotImplementedException();

    public Task<IReadOnlyList<MediaItem>> SearchAsync(VenueId venue, string text, bool karaokeOnly, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken) => throw new NotImplementedException();
}
