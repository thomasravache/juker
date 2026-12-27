using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma busca fora do catálogo feita por uma comanda numa noite. Some depois que a noite acaba.</summary>
internal sealed class ExternalSearch : ITenantScoped
{
    private ExternalSearch()
    {
    }

    public ExternalSearch(Guid id, GuestIdentity guest, string text, string key, bool karaoke, bool isSpent, DateTimeOffset now)
    {
        Id = id;
        VenueId = guest.Venue;
        Night = guest.Night;
        Comanda = guest.Comanda;
        Text = text;
        Key = key;
        Karaoke = karaoke;
        IsSpent = isSpent;
        RequestedAt = now;
    }

    public Guid Id { get; private set; }

    public VenueId VenueId { get; private set; }

    public DateOnly Night { get; private set; }

    public int Comanda { get; private set; }

    /// <summary>O texto como a comanda digitou.</summary>
    public string Text { get; private set; } = null!;

    /// <summary>A mesma de <see cref="SavedResult.Key"/>.</summary>
    public string Key { get; private set; } = null!;

    /// <summary>Se a comanda procurava a versão karaokê.</summary>
    public bool Karaoke { get; private set; }

    /// <summary>Se gasta da comanda. Falso quando o resultado já estava guardado.</summary>
    public bool IsSpent { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>As músicas achadas, na ordem do fornecedor. Nulo enquanto a chamada está no ar.</summary>
    public Guid[]? MediaIds { get; private set; }

    public void Answer(Guid[] mediaIds) => MediaIds = mediaIds;
}
