using System.Globalization;
using CsvHelper;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>As linhas do CSV: as músicas certas e o primeiro erro de cada linha errada (SPEC-0015, seção 6).</summary>
internal sealed class SheetLines
{
    private const int MaxLetters = Media.MaxTextLength;
    private const char ByteOrderMark = '\uFEFF';

    private static readonly string[] Header = ["titulo", "artista", "tipo", "youtube", "duracao", "casa"];
    private static readonly string[] DurationFormats = [@"m\:ss", @"h\:mm\:ss"];

    private readonly List<SheetSong> _songs = [];
    private readonly List<string> _errors = [];
    private readonly Dictionary<string, long> _lineOfVideo = new(StringComparer.Ordinal);

    private SheetLines()
    {
    }

    /// <summary>Se a primeira linha é o cabeçalho.</summary>
    public bool HasHeader { get; private set; }

    /// <summary>Quantas músicas há depois da primeira linha, certas ou erradas. A leitura para na primeira além do limite.</summary>
    public int Count { get; private set; }

    /// <summary>Se alguma linha é da playlist da casa.</summary>
    public bool HasHouse { get; private set; }

    public IReadOnlyList<SheetSong> Songs => _songs;

    public IReadOnlyList<string> Errors => _errors;

    public static SheetLines Read(string text, int maxSongs)
    {
        var lines = new SheetLines();
        CsvMalformedReason? quotes = null;
        var options = new CsvReaderOptions
        {
            Separator = ';',
            HasHeader = false,
            SkipEmptyLines = false,
            AllowLineBreaksInQuotes = false,
            TrackLineNumbers = true,
            OnMalformedRecord = record => quotes = record.Reason,
        };

        using var csv = CsvReader.Create(new StringReader(text.TrimStart(ByteOrderMark)), options, leaveOpen: false);
        while (lines.Count <= maxSongs)
        {
            quotes = null;
            if (!csv.Read())
            {
                break;
            }

            string[] fields = [.. Enumerable.Range(0, csv.FieldCount).Select(index => csv.GetString(index).Trim())];
            lines.Add(csv.LineNumber, fields, quotes is { } reason && IsLeftOpen(reason, csv));
        }

        return lines;
    }

    // O leitor só conta o primeiro problema da linha: aspas soltas num campo escondem as que não fecham mais adiante.
    private static bool IsLeftOpen(CsvMalformedReason reason, CsvReader csv) =>
        reason is CsvMalformedReason.LineBreakInQuotes or CsvMalformedReason.UnterminatedQuote
        || IsLeftOpen(csv.GetRawSpan(csv.FieldCount - 1));

    // Aspas sem fechar levam o resto da linha, então só podem estar no último campo.
    private static bool IsLeftOpen(ReadOnlySpan<byte> lastField)
    {
        if (lastField is not [(byte)'"', .. var rest])
        {
            return false;
        }

        while (rest.IndexOf((byte)'"') is var quote and >= 0)
        {
            var isDoubled = quote + 1 < rest.Length && rest[quote + 1] == (byte)'"';
            if (!isDoubled)
            {
                return false;
            }

            rest = rest[(quote + 2)..];
        }

        return true;
    }

    private static string WithoutProtection(string text) => text is ['\'', '=' or '+' or '-' or '@' or '\'', ..] ? text[1..] : text;

    private static MediaKind? ReadKind(string text) => PlainText.Of(text) switch
    {
        "clipe" => MediaKind.Clip,
        "karaoke" => MediaKind.Karaoke,
        "letra" => MediaKind.Lyric,
        "ao-vivo" => MediaKind.Live,
        "outro" => MediaKind.Other,
        _ => null,
    };

    private static TimeSpan? ReadDuration(string text) =>
        TimeSpan.TryParseExact(text, DurationFormats, CultureInfo.InvariantCulture, out var duration) && duration > TimeSpan.Zero
            ? duration
            : null;

    private static bool? ReadHouse(string text) => PlainText.Of(text) switch
    {
        "sim" => true,
        "" => false,
        _ => null,
    };

    private void Add(long line, string[] fields, bool isLeftOpen)
    {
        if (line == 1)
        {
            HasHeader = fields.Select(PlainText.Of).SequenceEqual(Header, StringComparer.Ordinal);
            return;
        }

        if (!isLeftOpen && Array.TrueForAll(fields, field => field.Length == 0))
        {
            return;
        }

        Count++;
        var error = isLeftOpen ? "aspas sem fechar."
            : fields.Length != Header.Length ? $"são {Header.Length} colunas, e esta tem {fields.Length}."
            : AddSong(line, fields);
        if (error is not null)
        {
            _errors.Add($"Linha {line}: {error}");
        }
    }

    // Lê a linha inteira antes de procurar o erro: a casa e o vídeo contam mesmo na linha recusada por outro motivo.
    private string? AddSong(long line, string[] fields)
    {
        var title = WithoutProtection(fields[0]);
        var artist = WithoutProtection(fields[1]);
        var kind = ReadKind(fields[2]);
        var videoId = VideoLink.ReadId(fields[3]);
        var duration = ReadDuration(fields[4]);
        var house = ReadHouse(fields[5]);

        HasHouse |= house is true;
        var firstLine = videoId is null || _lineOfVideo.TryAdd(videoId, line) ? line : _lineOfVideo[videoId];

        var error = title.Length == 0 ? "falta o título."
            : title.Length > MaxLetters ? $"título com mais de {MaxLetters} letras."
            : artist.Length == 0 ? "falta o artista."
            : artist.Length > MaxLetters ? $"artista com mais de {MaxLetters} letras."
            : kind is null ? "tipo inválido. Use clipe, karaoke, letra, ao-vivo ou outro."
            : videoId is null ? "vídeo do YouTube inválido."
            : duration is null ? "duração inválida."
            : house is null ? "a coluna casa aceita só sim ou vazio."
            : firstLine != line ? $"vídeo repetido, já está na linha {firstLine}."
            : null;
        if (error is null)
        {
            _songs.Add(new SheetSong(title, artist, kind!.Value, videoId!, duration!.Value, house!.Value));
        }

        return error;
    }
}
