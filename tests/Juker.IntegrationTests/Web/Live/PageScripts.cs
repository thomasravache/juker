using System.Text.RegularExpressions;

namespace Juker.IntegrationTests.Web.Live;

/// <summary>Os scripts que uma página carrega.</summary>
internal static partial class PageScripts
{
    /// <summary>O <c>src</c> de cada <c>script</c> da página.</summary>
    public static IReadOnlyList<string> In(string page) => [.. Source().Matches(page).Select(match => match.Groups["address"].Value)];

    /// <summary>Se o endereço é o do arquivo, com a impressão digital: <c>/js/live.abc123.js</c> para <c>js/live.js</c>.</summary>
    public static bool IsFor(string address, string script)
    {
        var name = $"/{Path.ChangeExtension(script, extension: null)}.";
        return address.StartsWith(name, StringComparison.Ordinal)
            && address.EndsWith(".js", StringComparison.Ordinal)
            && address.Length > name.Length + ".js".Length;
    }

    [GeneratedRegex("<script\\b[^>]*\\bsrc=\"(?<address>[^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Source();
}
