using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace Juker.IntegrationTests.Web;

/// <summary>Lê o HTML de uma página como quem a vê, sem depender de como o Razor escreve os acentos.</summary>
internal static partial class PageContent
{
    /// <summary>O HTML da resposta, com as entidades (<c>&amp;#xE3;</c>) já em texto.</summary>
    public static async Task<string> ReadPageAsync(this HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>O texto de cada <c>h1</c> da página.</summary>
    public static IReadOnlyList<string> HeadingsOf(string page) =>
        [.. Heading().Matches(page).Select(match => match.Groups["text"].Value.Trim())];

    /// <summary>O endereço de cada folha de estilo que a página carrega.</summary>
    public static IReadOnlyList<string> StylesheetsOf(string page) =>
        [.. Link().Matches(page)
            .Select(match => match.Value)
            .Where(link => link.Contains("rel=\"stylesheet\"", StringComparison.Ordinal))
            .Select(link => Href().Match(link).Groups["address"].Value)];

    [GeneratedRegex("<h1[^>]*>(?<text>.*?)</h1>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Heading();

    [GeneratedRegex("<link\\b[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Link();

    [GeneratedRegex("\\bhref=\"(?<address>[^\"]*)\"", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Href();
}
