using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>
/// O que o cliente de um bar pode pedir (SPEC-0055, seção 4; SPEC-0057, seção 6). A busca, as sugestões, o pedido e o link usam esta
/// mesma função: o que a tela esconde é o que o servidor recusa.
/// </summary>
public static class RequestRule
{
    /// <summary>
    /// Se as regras do bar deixam o cliente pedir a música. Se ela toca e se cabe na duração máxima são outras perguntas, de quem
    /// chama.
    /// </summary>
    public static bool Allows(KnownSong song, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(song);
        ArgumentNullException.ThrowIfNull(rules);

        return (rules.Karaoke || song.Item.Kind != MediaKind.Karaoke) && IsOfVenueGenre(song, rules);
    }

    // Sem gênero escolhido, o bar toca de tudo. O gênero da que veio de fora ninguém sabe: ela depende só da caixa do bar.
    private static bool IsOfVenueGenre(KnownSong song, VenueRules rules) =>
        rules.Genres == Genres.None
        || (song.IsExternal ? rules.ExternalSongsOfAnyGenre : (song.Genres & rules.Genres) != Genres.None);
}
