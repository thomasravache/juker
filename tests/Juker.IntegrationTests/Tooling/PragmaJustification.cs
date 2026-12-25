namespace Juker.IntegrationTests.Tooling;

/// <summary>
/// Regra do <c>#pragma warning disable</c> (SPEC-0002:UT-03): comentário de justificativa na mesma linha ou na anterior,
/// menos em arquivo de uma pasta <c>Migrations</c> (SPEC-0031).
/// </summary>
internal static class PragmaJustification
{
    private const string PragmaDisable = "#pragma warning disable";
    private const string MigrationsDirectory = "Migrations";

    /// <summary>As supressões sem justificativa do arquivo, como <c>caminho:linha</c> relativo à raiz do repositório.</summary>
    public static IEnumerable<string> Missing(string file)
    {
        var relativePath = Path.GetRelativePath(RepositoryPaths.Root, file);
        if (IsMigration(relativePath))
        {
            yield break;
        }

        var lines = File.ReadAllLines(file);
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (!line.StartsWith(PragmaDisable, StringComparison.Ordinal))
            {
                continue;
            }

            var sameLine = HasComment(line[PragmaDisable.Length..]);
            var previousLine = index > 0 && IsCommentLine(lines[index - 1]);
            if (!sameLine && !previousLine)
            {
                yield return $"{relativePath}:{index + 1}";
            }
        }
    }

    // Código gerado pelo `dotnet ef migrations add`, que entra no repositório sem edição
    private static bool IsMigration(string path) =>
        Path.GetDirectoryName(path)!.Split(Path.DirectorySeparatorChar).Contains(MigrationsDirectory, StringComparer.Ordinal);

    private static bool HasComment(string text)
    {
        var start = text.IndexOf("//", StringComparison.Ordinal);
        return start >= 0 && !string.IsNullOrWhiteSpace(text[(start + 2)..]);
    }

    private static bool IsCommentLine(string line)
    {
        var trimmed = line.Trim();
        return trimmed.StartsWith("//", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(trimmed[2..]);
    }
}
