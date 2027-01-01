using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>A coluna <c>genero</c> da planilha (SPEC-0056, seção 6). Quem lê e escreve o valor dela é <see cref="GenreList"/>.</summary>
internal static class SheetGenre
{
    /// <summary>O que a coluna e a opção <c>--genre</c> aceitam, como os erros das duas mostram: <c>rock, pop, … ou blues-jazz</c>.</summary>
    public static readonly string Accepted =
        $"{string.Join(", ", GenreList.All.SkipLast(1).Select(genre => genre.Slug))} ou {GenreList.All[^1].Slug}";
}
