using System.Globalization;
using System.Text;
using CsvHelper;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>Escreve a planilha que o <c>import-catalog</c> lê (SPEC-0016, seção 6).</summary>
public static class SheetWriter
{
    private const char ByteOrderMark = '\uFEFF';

    /// <summary>Escreve o BOM, o cabeçalho e uma linha por vídeo, na ordem recebida.</summary>
    /// <param name="videos">Só vídeos que entram, sem repetição e com duração.</param>
    /// <param name="house">Se todas as linhas são da playlist da casa.</param>
    /// <param name="genres">Os gêneros de todas as linhas (SPEC-0056); sem nenhum, a planilha não tem a coluna <c>genero</c>.</param>
    public static void Write(
        TextWriter writer, IReadOnlyList<ListedVideo> videos, MediaKind kind, bool house, Genres genres = Genres.None)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(videos);

        // O CsvWriter não põe o BOM quando escreve num TextWriter.
        writer.Write(ByteOrderMark);
        using var csv = CsvWriter.Create(writer, new CsvWriterOptions { Separator = ';' }, leaveOpen: true);

        // Sem gênero, a coluna nem sai: vazia, ela tiraria na importação o gênero que a música já tem.
        var hasGenres = genres is not Genres.None;
        string[] genre = hasGenres ? [GenreList.Write(genres)] : [];
        WriteLine(csv, hasGenres ? SheetLines.HeaderWithGenres : SheetLines.Header);
        foreach (var video in videos)
        {
            WriteLine(
                csv,
                [
                    AsText(video.Title),
                    AsText(video.Channel),
                    SheetKind.Write(kind),
                    $"https://youtu.be/{video.Id}",
                    video.Duration!.Value.ToString(@"m\:ss", CultureInfo.InvariantCulture),
                    house ? "sim" : "",
                    .. genre,
                ]);
        }
    }

    private static void WriteLine(CsvWriter csv, params ReadOnlySpan<string> fields)
    {
        foreach (var field in fields)
        {
            csv.WriteField(field);
        }

        csv.EndRecord();
    }

    // Numa linha só, e com um apóstrofo na frente do que a planilha leria como fórmula. O import-catalog tira o apóstrofo.
    private static string AsText(string text)
    {
        var line = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            line.Append(BreaksSheet(rune) ? " " : rune.ToString());
        }

        var trimmed = line.ToString().Trim();
        return trimmed is ['=' or '+' or '-' or '@' or '\'', ..] ? $"'{trimmed}" : trimmed;
    }

    // Quebra de linha, caractere de controle e U+FFFD, que também é como chega aqui um pedaço de emoji: o import-catalog
    // recusa a planilha inteira por um U+FFFD ou por um caractere nulo.
    private static bool BreaksSheet(Rune rune) =>
        rune == Rune.ReplacementChar
        || Rune.GetUnicodeCategory(rune)
            is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
