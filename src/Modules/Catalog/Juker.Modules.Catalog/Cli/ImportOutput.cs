using System.Globalization;
using Juker.Modules.Catalog.Features.ImportSongs;

namespace Juker.Modules.Catalog.Cli;

/// <summary>O texto que <c>import-catalog</c> mostra quando dá certo (SPEC-0015, seção 6).</summary>
internal static class ImportOutput
{
    public static string Text(ImportedSongs imported)
    {
        var total = imported.Added + imported.Updated;
        var songs = string.Create(
            CultureInfo.InvariantCulture,
            $"{(total == 1 ? "Importada" : "Importadas")} {Count(total, "música")} ({Count(imported.Added, "nova")}, {Count(imported.Updated, "atualizada")}).");
        return imported.HousePlaylist is { } size
            ? string.Create(CultureInfo.InvariantCulture, $"{songs} Playlist da casa: {size}.")
            : songs;
    }

    // Só o número 1 pede singular.
    private static string Count(int number, string word) =>
        string.Create(CultureInfo.InvariantCulture, $"{number} {word}{(number == 1 ? "" : "s")}");
}
