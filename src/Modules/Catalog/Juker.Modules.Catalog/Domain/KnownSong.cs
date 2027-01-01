using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>
/// Uma música com o que a <see cref="RequestRule"/> precisa saber dela e o <see cref="MediaItem"/> não diz. Os três dados são da mesma
/// linha do banco: quem lê a música traz os três de uma vez (SPEC-0057).
/// </summary>
public sealed record KnownSong
{
    public required MediaItem Item { get; init; }

    /// <summary>Os gêneros que a planilha deu. A que veio de fora não tem nenhum.</summary>
    public required Genres Genres { get; init; }

    /// <summary>Se veio de uma busca fora do catálogo ou de um link e ninguém a importou.</summary>
    public required bool IsExternal { get; init; }
}
