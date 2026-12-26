namespace Juker.E2ETests.Tv;

/// <summary>Uma música do catálogo de um teste. O código do vídeo diz ao player falso o que fazer.</summary>
internal sealed record BarSong(string Title, string VideoId)
{
    public const string SheetHeader = "titulo;artista;tipo;youtube;duracao;casa";

    public string Artist { get; init; } = "Artista de Teste";

    /// <summary>Se é da playlist da casa.</summary>
    public bool IsHouse { get; init; }

    /// <summary>A linha da planilha do <c>import-catalog</c>. A duração dela é só a do catálogo.</summary>
    public string ToSheetLine() => $"{Title};{Artist};clipe;{VideoId};3:00;{(IsHouse ? "sim" : "")}";
}
