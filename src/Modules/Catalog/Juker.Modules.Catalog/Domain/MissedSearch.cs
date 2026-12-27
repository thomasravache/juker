using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Um texto que o bar procurou numa noite e não achou, e quantas vezes. Quem procurou não fica guardado.</summary>
internal sealed class MissedSearch : ITenantScoped
{
    /// <summary>Quantos textos diferentes o bar guarda por noite. Passando disso, só os que já existem continuam contando.</summary>
    public const int MaxPerNight = 1_000;

    private MissedSearch()
    {
    }

    public VenueId VenueId { get; private set; }

    public DateOnly Night { get; private set; }

    /// <summary>O texto de <see cref="TextOf"/>.</summary>
    public string Text { get; private set; } = null!;

    public int Times { get; private set; }

    /// <summary>O texto como ele é contado: o que a busca usa e, na de só karaokê, com essa palavra. Vazio não entra na conta.</summary>
    public static string TextOf(string typed, bool karaokeOnly) => karaokeOnly ? KaraokeText.KeyOf(typed) : SongSearch.KeyOf(typed);
}
