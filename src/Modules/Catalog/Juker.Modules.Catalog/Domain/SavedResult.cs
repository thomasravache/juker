using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>O que um texto achou fora do catálogo. Vale para o servidor inteiro, sem dizer quem procurou.</summary>
internal sealed class SavedResult(string key, VenueId venueId) : ITenantScoped
{
    /// <summary>Por quanto tempo o resultado serve.</summary>
    public static readonly TimeSpan Validity = TimeSpan.FromDays(7);

    /// <summary>
    /// O texto normalizado, de <see cref="SongSearch.KeyOf"/>, ou, na busca de karaokê, de <see cref="KaraokeText.ModeKeyOf"/>.
    /// </summary>
    public string Key { get; private set; } = key;

    /// <summary>O bar que fez a última chamada.</summary>
    public VenueId VenueId { get; private set; } = venueId;

    public Guid[] MediaIds { get; private set; } = [];

    public DateTimeOffset SavedAt { get; private set; }

    public void Renew(VenueId venueId, Guid[] mediaIds, DateTimeOffset now)
    {
        VenueId = venueId;
        MediaIds = mediaIds;
        SavedAt = now;
    }
}
