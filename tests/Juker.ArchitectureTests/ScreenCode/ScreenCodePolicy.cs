using System.Text.RegularExpressions;

namespace Juker.ArchitectureTests.ScreenCode;

/// <summary>
/// As regras de texto das telas (SPEC-0007, seção 6): o que não funciona ou não é seguro numa página desenhada no
/// servidor, nos <c>.razor</c> de <c>src/</c> e nos <c>.razor</c>, <c>.cs</c>, <c>.js</c> e <c>.css</c> de <c>src/Web/</c>.
/// </summary>
public static partial class ScreenCodePolicy
{
    private static readonly string[] WebFiles = ["*.razor", "*.cs", "*.js", "*.css"];

    /// <summary>Varre a pasta <c>src/</c> de <paramref name="root"/>, que é a raiz do repositório ou a de um exemplo.</summary>
    public static IReadOnlyList<ScreenCodeViolation> Scan(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        var source = Path.GetFullPath(Path.Combine(root, "src"));
        var web = Path.Combine(source, "Web");
        var scripts = Path.Combine(web, "Juker.Web", "wwwroot", "js");
        return
        [
            .. Find(source, ["*.razor"], InRazor()),
            .. Find(web, WebFiles, InWeb()),
            .. Find(web, WebFiles, InnerHtml(), except: Path.Combine(scripts, "live.js")),
            .. Find(web, ["*.js"], YouTube(), except: Path.Combine(scripts, "tv", "youtube.js")),
        ];
    }

    private static IEnumerable<ScreenCodeViolation> Find(string directory, string[] patterns, Regex forbidden, string? except = null) =>
        from pattern in patterns
        from file in RepositoryPaths.SourceFiles(directory, pattern)
        where !string.Equals(file, except, StringComparison.Ordinal)
        let text = File.ReadAllText(file)
        from match in forbidden.Matches(text)
        select new ScreenCodeViolation(file, text.AsSpan(0, match.Index).Count('\n') + 1, match.Value);

    /// <summary>
    /// Na ordem: diretiva de interatividade; <c>@onclick=</c> e <c>@onclick:preventDefault</c>; atributo <c>onclick=</c>, mas
    /// não <c>Once=</c> nem <c>data-once=</c>; atributo <c>style</c>; <c>&lt;style&gt;</c>; <c>&lt;script&gt;</c> sem
    /// <c>src</c>, mesmo quebrado em linhas; e o token de formulário, que a regra de origem substitui.
    /// </summary>
    [GeneratedRegex(
        @"@rendermode" +
        @"|@on[a-z]+(?::\w+|\s*=)" +
        @"|(?<![\w@.-])(?:on|On(?=[A-Z])|ON)[a-zA-Z]+\s*=(?![=>])" +
        @"|(?<![\w@.-])(?i:style)\s*=(?![=>])" +
        @"|<(?i:style)\b" +
        @"|<(?i:script)\b(?![^>]*\s(?i:src)\s*=)" +
        @"|<AntiforgeryToken",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex InRazor();

    [GeneratedRegex(
        @"blazor\.web\.js|MarkupString|insertAdjacentHTML|outerHTML|(?<=[""'`(]\s*)data:",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex InWeb();

    [GeneratedRegex("innerHTML", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex InnerHtml();

    [GeneratedRegex("youtube", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex YouTube();
}
