#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0016): lança NotImplementedException até a implementação
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>Escreve a planilha que o <c>import-catalog</c> lê (SPEC-0016, seção 6).</summary>
public static class SheetWriter
{
    /// <summary>Escreve o BOM, o cabeçalho e uma linha por vídeo, na ordem recebida.</summary>
    /// <param name="videos">Só vídeos que entram, sem repetição e com duração.</param>
    /// <param name="house">Se todas as linhas são da playlist da casa.</param>
    public static void Write(TextWriter writer, IReadOnlyList<ListedVideo> videos, MediaKind kind, bool house) =>
        throw new NotImplementedException();
}
