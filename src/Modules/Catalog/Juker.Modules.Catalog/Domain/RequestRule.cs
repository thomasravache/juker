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
    // Esqueleto do contrato (SPEC-0057): ainda só a regra do karaokê, sem olhar os gêneros nem se a música veio de fora.
    public static bool Allows(KnownSong song, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(song);

        return Allows(song.Item, rules);
    }

    // Esqueleto do contrato (SPEC-0057): é de quem chama hoje, com a música sem os gêneros. Sai quando todos passarem a KnownSong.
    public static bool Allows(MediaItem song, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(song);
        ArgumentNullException.ThrowIfNull(rules);

        return rules.Karaoke || song.Kind != MediaKind.Karaoke;
    }
}
