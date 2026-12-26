using System.Globalization;

namespace Juker.TestKit.E2E;

/// <summary>A conta do peso das telas do cliente (SPEC-0036, seção 6).</summary>
/// <param name="Total">Os bytes recebidos.</param>
/// <param name="Problem">
/// Nulo dentro do limite. Acima dele, uma linha com o total e o limite, em bytes e sem separador de milhar, e uma linha para cada um
/// dos 5 arquivos mais pesados, do maior para o menor, com o endereço e os bytes.
/// </param>
public sealed record PageWeight(long Total, string? Problem)
{
    /// <summary>O limite de tudo o que a página de entrada carrega: 130 KB.</summary>
    public const int EntryLimit = 133_120;

    /// <summary>O limite do JavaScript de Entrar, Buscar e Fila: 35 KB.</summary>
    public const int ScriptLimit = 35_840;

    private const int HeaviestShown = 5;

    /// <summary>O peso da página de entrada: tudo o que ela recebeu.</summary>
    public static PageWeight OfEntry(IReadOnlyCollection<ReceivedFile> files) => Of(files, EntryLimit);

    /// <summary>
    /// O peso do JavaScript: só os arquivos <c>.js</c>, cada endereço uma vez, com o que ele pesou quando veio pela rede.
    /// </summary>
    public static PageWeight OfScripts(IReadOnlyCollection<ReceivedFile> files) => Of(
        [.. files.Where(IsScript).GroupBy(file => file.Url, StringComparer.Ordinal).Select(same => same.MaxBy(file => file.Bytes)!)],
        ScriptLimit);

    private static bool IsScript(ReceivedFile file) => new Uri(file.Url).AbsolutePath.EndsWith(".js", StringComparison.Ordinal);

    private static PageWeight Of(IReadOnlyCollection<ReceivedFile> files, int limit)
    {
        var total = files.Sum(file => file.Bytes);
        if (total <= limit)
        {
            return new PageWeight(total, null);
        }

        var heaviest = files.OrderByDescending(file => file.Bytes).Take(HeaviestShown)
            .Select(file => string.Create(CultureInfo.InvariantCulture, $"{file.Url}: {file.Bytes} bytes"));
        var summary = string.Create(CultureInfo.InvariantCulture, $"Vieram {total} bytes, e o limite é {limit}. Os mais pesados:");
        return new PageWeight(total, string.Join('\n', [summary, .. heaviest]));
    }
}
