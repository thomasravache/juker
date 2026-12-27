using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>
/// Um link que uma comanda gastou numa noite. Só serve para contar: não diz qual era o vídeo, e some depois que a noite acaba.
/// </summary>
internal sealed class PastedLink : ITenantScoped
{
    /// <summary>Quantos cada comanda tem por noite.</summary>
    public const int MaxPerNight = 10;

    private PastedLink()
    {
    }

    public PastedLink(Guid id, GuestIdentity guest, DateTimeOffset now)
    {
        Id = id;
        VenueId = guest.Venue;
        Night = guest.Night;
        Comanda = guest.Comanda;
        PastedAt = now;
    }

    public Guid Id { get; private set; }

    public VenueId VenueId { get; private set; }

    public DateOnly Night { get; private set; }

    public int Comanda { get; private set; }

    public DateTimeOffset PastedAt { get; private set; }

    /// <summary>Se o fornecedor respondeu. Falso enquanto a consulta está no ar.</summary>
    public bool IsAnswered { get; private set; }
}
