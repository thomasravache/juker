#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0015): lança NotImplementedException até a implementação
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>A regra da busca: quais músicas o texto acha e em que ordem (SPEC-0015, seção 6).</summary>
public static class SongSearch
{
    /// <summary>Se o texto tem o que buscar: 2 caracteres ou mais, com alguma palavra. Sem isso, a busca não vai para o log.</summary>
    public static bool HasWords(string text) => throw new NotImplementedException();

    /// <summary>Até 20 músicas, na ordem em que aparecem para o cliente.</summary>
    /// <param name="text">O texto como foi digitado.</param>
    /// <param name="karaokeOnly">Só as do tipo <see cref="MediaKind.Karaoke"/>.</param>
    /// <param name="songs">As músicas que tocam no bar, em qualquer ordem.</param>
    public static IReadOnlyList<MediaItem> Find(string text, bool karaokeOnly, IReadOnlyList<MediaItem> songs) =>
        throw new NotImplementedException();
}
