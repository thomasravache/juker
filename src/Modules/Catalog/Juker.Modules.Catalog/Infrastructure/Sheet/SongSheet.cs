using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>A planilha de músicas do <c>import-catalog</c>, já lida (SPEC-0015, seção 6).</summary>
/// <param name="Songs">As músicas, na ordem do arquivo. Só valem se não há linha com erro.</param>
/// <param name="LineErrors">
/// O que o comando mostra quando há linhas com erro: o texto das 20 primeiras e, no fim, quantas são. Vazia: nenhuma.
/// </param>
/// <param name="HasGenres">Se a planilha tem a coluna <c>genero</c> (SPEC-0056). Sem ela, a importação não mexe no gênero.</param>
public sealed record SongSheet(IReadOnlyList<SheetSong> Songs, IReadOnlyList<string> LineErrors, bool HasGenres)
{
    private const int MaxCharacters = 5_000_000;
    private const int MaxSongs = 5_000;
    private const int ShownErrors = 20;

    private static readonly Error TooBig =
        new("SHEET_TOO_BIG", "O arquivo passa do limite de 5.000 músicas ou 5 MB.", ErrorType.Validation);

    private static readonly Error NotUtf8 =
        new("SHEET_NOT_UTF8", "O arquivo não está em UTF-8. Salve a planilha como CSV UTF-8.", ErrorType.Validation);

    private static readonly Error WrongHeader = new(
        "SHEET_WRONG_HEADER",
        "A primeira linha precisa ser esta: titulo;artista;tipo;youtube;duracao;casa",
        ErrorType.Validation);

    private static readonly Error NoSongs = new("SHEET_NO_SONGS", "O arquivo não tem nenhuma música.", ErrorType.Validation);

    private static readonly Error HouseWithoutVenue =
        new("SHEET_HOUSE_WITHOUT_VENUE", "A coluna casa precisa de --venue.", ErrorType.Validation);

    /// <summary>Lê o CSV, sem passar do limite de tamanho. A falha é um erro do arquivo inteiro.</summary>
    /// <param name="reader">O texto, com ou sem BOM; o que não era UTF-8 chega como <c>U+FFFD</c>.</param>
    /// <param name="hasVenue">Se o comando recebeu <c>--venue</c>; sem ele, linha com <c>sim</c> é erro do arquivo.</param>
    public static Result<SongSheet> Read(TextReader reader, bool hasVenue)
    {
        ArgumentNullException.ThrowIfNull(reader);

        // Um caractere além do limite já diz que o arquivo passa dele, sem ler o resto.
        var buffer = new char[MaxCharacters + 1];
        var length = reader.ReadBlock(buffer, 0, buffer.Length);
        if (length > MaxCharacters)
        {
            return Result<SongSheet>.Failure(TooBig);
        }

        var text = new string(buffer, 0, length);
        var lines = SheetLines.Read(text, MaxSongs);

        // Só o primeiro erro, na ordem da tabela da SPEC-0015. O caractere nulo, que o Postgres não guarda em texto, também
        // não é de um CSV em UTF-8: vem de UTF-16 ou de arquivo binário.
        var error = lines.Count > MaxSongs ? TooBig
            : text.AsSpan().ContainsAny('\uFFFD', '\0') ? NotUtf8
            : !lines.HasHeader ? WrongHeader
            : lines.Count == 0 ? NoSongs
            : lines.HasHouse && !hasVenue ? HouseWithoutVenue
            : null;

        // Esqueleto do contrato (SPEC-0056): o cabeçalho com a coluna genero ainda é recusado.
        return error is null
            ? Result<SongSheet>.Success(new SongSheet(lines.Songs, Show(lines.Errors), HasGenres: false))
            : Result<SongSheet>.Failure(error);
    }

    private static IReadOnlyList<string> Show(IReadOnlyList<string> errors) => errors.Count == 0
        ? []
        : [.. errors.Take(ShownErrors), $"Nada foi importado: {errors.Count} {(errors.Count == 1 ? "linha" : "linhas")} com erro."];
}
