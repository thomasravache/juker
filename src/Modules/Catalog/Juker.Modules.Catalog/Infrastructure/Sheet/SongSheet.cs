#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0015): lança NotImplementedException até a implementação
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>A planilha de músicas do <c>import-catalog</c>, já lida (SPEC-0015, seção 6).</summary>
/// <param name="Songs">As músicas, na ordem do arquivo. Só valem se não há linha com erro.</param>
/// <param name="LineErrors">
/// O que o comando mostra quando há linhas com erro: o texto das 20 primeiras e, no fim, quantas são. Vazia: nenhuma.
/// </param>
public sealed record SongSheet(IReadOnlyList<SheetSong> Songs, IReadOnlyList<string> LineErrors)
{
    /// <summary>Lê o CSV, sem passar do limite de tamanho. A falha é um erro do arquivo inteiro.</summary>
    /// <param name="reader">O texto, com ou sem BOM; o que não era UTF-8 chega como <c>U+FFFD</c>.</param>
    /// <param name="hasVenue">Se o comando recebeu <c>--venue</c>; sem ele, linha com <c>sim</c> é erro do arquivo.</param>
    public static Result<SongSheet> Read(TextReader reader, bool hasVenue) => throw new NotImplementedException();
}
