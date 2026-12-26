using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>A coluna <c>tipo</c> da planilha (SPEC-0015, seção 6).</summary>
internal static class SheetKind
{
    /// <summary>O tipo, com ou sem acento e maiúscula, ou nulo se o texto não é nenhum deles.</summary>
    public static MediaKind? Read(string text) => PlainText.Of(text) switch
    {
        "clipe" => MediaKind.Clip,
        "karaoke" => MediaKind.Karaoke,
        "letra" => MediaKind.Lyric,
        "ao-vivo" => MediaKind.Live,
        "outro" => MediaKind.Other,
        _ => null,
    };

    /// <summary>O texto que <see cref="Read"/> lê de volta.</summary>
    public static string Write(MediaKind kind) => kind switch
    {
        MediaKind.Clip => "clipe",
        MediaKind.Karaoke => "karaoke",
        MediaKind.Lyric => "letra",
        MediaKind.Live => "ao-vivo",
        MediaKind.Other => "outro",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Tipo sem texto na planilha."),
    };
}
